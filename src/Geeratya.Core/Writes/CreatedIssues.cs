using Geeratya.Core.Detail;
using Geeratya.Core.State;
using Geeratya.Core.Views;
using Geeratya.Jira.Issues.Models;
using Geeratya.Jira.Search.Models;

namespace Geeratya.Core.Writes;

/// <summary>
/// Lists a just created issue under its parent at once, in every tab, and keeps it there when the next read does not
/// return it yet: Jira's search lags behind a create. <see cref="Apply"/> only adds what is missing, so it runs after
/// every reply that replaces rows; an entry is forgotten after <see cref="Lag"/>, on delete, and when its parent or
/// type changes. Pure.
/// </summary>
public static class CreatedIssues
{
    /// <summary>How long a read is allowed to miss a new issue.</summary>
    public static readonly TimeSpan Lag = TimeSpan.FromMinutes(2);

    public static AppState Remember(AppState state, CreatedChild created)
    {
        var next = With(state, [.. state.Session.Created, created]);

        return Apply(next, created.At);
    }

    /// <summary>Adds the remembered issues where they are missing; entries older than <see cref="Lag"/> at
    /// <paramref name="now"/> go.</summary>
    public static AppState Apply(AppState state, DateTimeOffset now)
    {
        if (state.Session.Created.Count == 0)
        {
            return state;
        }

        var kept = Current(state.Session.Created, now);
        var next = kept.Count == state.Session.Created.Count ? state : With(state, kept);

        foreach (var created in kept)
        {
            next = DetailReducer.MapDetails(next, detail => Listed(detail, created));
            next = InRows(next, created);
        }

        return next;
    }

    /// <summary>
    /// The remembered issues added to one opened issue. A reply is merged with this before it is laid out, so the
    /// cursor stays on a new row the reply itself does not name.
    /// </summary>
    public static DetailState Into(IReadOnlyList<CreatedChild> created, DetailState detail, DateTimeOffset now)
    {
        return Current(created, now).Aggregate(detail, Listed);
    }

    /// <summary>A write changed or removed rows: the remembered copies follow (a null result forgets one).</summary>
    public static AppState Map(AppState state, Func<IssueSummary, IssueSummary?> map)
    {
        if (state.Session.Created.Count == 0)
        {
            return state;
        }

        CreatedChild[] mapped =
        [
            .. state.Session.Created
                .Select(created => map(created.Row) is { } row ? created with { Row = row } : null)
                .OfType<CreatedChild>(),
        ];

        return With(state, mapped);
    }

    /// <summary>The issues are gone, or moved: neither they nor what was created under them is listed again.</summary>
    public static AppState Forget(AppState state, IReadOnlyList<string> keys)
    {
        if (state.Session.Created.Count == 0)
        {
            return state;
        }

        CreatedChild[] kept =
        [
            .. state.Session.Created.Where(created =>
                !keys.Contains(created.Row.Key, StringComparer.OrdinalIgnoreCase)
                && !keys.Contains(created.ParentKey, StringComparer.OrdinalIgnoreCase)),
        ];

        return With(state, kept);
    }

    private static IReadOnlyList<CreatedChild> Current(IReadOnlyList<CreatedChild> created, DateTimeOffset now)
    {
        return [.. created.Where(entry => now - entry.At <= Lag)];
    }

    private static AppState With(AppState state, IReadOnlyList<CreatedChild> created)
    {
        return state with { Session = state.Session with { Created = created } };
    }

    // The open parent: a sub-task joins its sub-task pane, a child issue the child pane (an epic's only).
    private static DetailState Listed(DetailState detail, CreatedChild created)
    {
        if (detail.Issue is not { } issue || !Same(detail.Key, created.ParentKey))
        {
            return detail;
        }

        var row = created.Row;
        var changed = detail;

        if (row.IssueType.IsSubtask && !issue.Subtasks.Any(stub => Same(stub.Key, row.Key)))
        {
            var stub = new IssueStub(row.Key, row.Summary, row.Status, row.IssueType);

            changed = changed with { Issue = issue with { Subtasks = [.. issue.Subtasks, stub] } };
        }

        // The child search also names a sub-task's assignee, so a sub-task's row goes there too.
        var listsChildren = row.IssueType.IsSubtask || issue.IssueType.HierarchyLevel >= DetailPaging.ParentLevel;

        if (listsChildren && detail.Children?.Any(child => Same(child.Key, row.Key)) != true)
        {
            changed = changed with { Children = [.. detail.Children ?? [], row] };
        }

        return changed;
    }

    // A board card of the parent counts and lists its sub-tasks.
    private static AppState InRows(AppState state, CreatedChild created)
    {
        var row = created.Row;

        if (!row.IssueType.IsSubtask)
        {
            return state;
        }

        var next = state;

        foreach (var tab in state.Session.Tabs)
        {
            if (!tab.Definition.Source.IsBoardBased())
            {
                continue;
            }

            var index = IndexOf(tab.Rows, created.ParentKey);

            if (index < 0 || tab.Rows[index].Subtasks.Any(stub => Same(stub.Key, row.Key)))
            {
                continue;
            }

            var subtask = new IssueSubtask(row.Key, row.Summary, row.Status, row.IssueType.Name)
            {
                Assignee = row.Assignee,
                AssigneeKnown = true,
            };
            var rows = tab.Rows.ToArray();

            rows[index] = rows[index] with { Subtasks = [.. rows[index].Subtasks, subtask] };
            next = ViewReducer.Replace(next, tab with { Rows = rows });
        }

        return next;
    }

    private static int IndexOf(IReadOnlyList<IssueSummary> rows, string key)
    {
        for (var index = 0; index < rows.Count; index++)
        {
            if (Same(rows[index].Key, key))
            {
                return index;
            }
        }

        return -1;
    }

    private static bool Same(string left, string right)
    {
        return string.Equals(left, right, StringComparison.OrdinalIgnoreCase);
    }
}
