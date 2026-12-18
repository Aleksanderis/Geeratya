using Geeratya.Core.Boards;
using Geeratya.Core.State;

namespace Geeratya.Core.Views;

/// <summary>
/// Keeps the query lanes of the active tab up to date while it is grouped by them (#1134): reads the definitions,
/// then matches the cards again whenever the rows changed (a load, a refresh, a write). Pure.
/// </summary>
public static class QueryLaneReducer
{
    public const string ReadingText = "Swimlanes by queries: reading the board's lanes...";
    public const string NoQueryLanesText = "This board has no query lanes.";
    public const string NotReadText = "Query lanes were not read: run :lanes queries to try again.";

    private static readonly IReadOnlyList<Effect> _noEffects = [];

    /// <summary>
    /// Runs after every command: what the active tab still needs to show its query lanes, added to the effects of
    /// <paramref name="result"/>.
    /// </summary>
    public static ReduceResult Follow(ReduceResult result)
    {
        var state = result.State;

        if (state.Session.Active is not { } id
            || ViewReducer.Find(state.Session.Tabs, id) is not
            {
                Swimlane: SwimlaneKind.Queries,
                Definition.Layout: ViewLayout.Columns,
            } tab)
        {
            return result;
        }

        if (tab.QueryLanes is null or { Phase: QueryLanePhase.Stale })
        {
            var (loading, effect) = Load(state, tab);

            return new ReduceResult(loading, [.. result.Effects, effect]);
        }

        if (!NeedsMatch(state, tab, tab.QueryLanes))
        {
            return result;
        }

        var lanes = tab.QueryLanes;
        var matching = ViewReducer.Replace(state, tab with { QueryLanes = lanes with { MatchingRows = tab.Rows } });
        var match = new MatchQueryLanesEffect(tab.Id, lanes.Lanes, tab.Rows, lanes.Assignment is not null);

        return new ReduceResult(matching, [.. result.Effects, match]);
    }

    /// <summary>
    /// The grouping picker or <c>:lanes</c> wants to know whether the board has query lanes: reads them unless that
    /// is known or on the way.
    /// </summary>
    internal static (AppState State, IReadOnlyList<Effect> Effects) Ensure(AppState state, TabState tab)
    {
        if (tab.QueryLanes is { Phase: QueryLanePhase.Loading or QueryLanePhase.Loaded })
        {
            return (state, _noEffects);
        }

        var (loading, effect) = Load(state, tab);

        return (loading, [effect]);
    }

    /// <summary>What a tab grouped by queries says while it has no lanes to show.</summary>
    internal static string WaitingText(TabState tab)
    {
        var failed = tab.QueryLanes
            is { Phase: QueryLanePhase.Failed }
            or { Phase: QueryLanePhase.Loaded, MatchingRows: null, MatchedRows: not null };

        if (failed)
        {
            return NotReadText;
        }

        return tab.Rows.Count == 0 && tab.Load is not Loading ? BoardViewOptions.NoLanesText : ReadingText;
    }

    /// <summary>
    /// The definitions arrived. A failure hides the grouping; a board without query lanes drops it. Both are said
    /// only to a tab grouped by queries.
    /// </summary>
    internal static AppState Loaded(AppState state, QueryLanesLoaded loaded)
    {
        if (ViewReducer.Find(state.Session.Tabs, loaded.Tab) is not { } tab)
        {
            return state;
        }

        var grouped = tab.Swimlane == SwimlaneKind.Queries;

        if (loaded.Failure is not null)
        {
            var failed = tab with { QueryLanes = new QueryLaneState(QueryLanePhase.Failed) };
            var replaced = ViewReducer.Replace(state, grouped ? ColumnsNavigation.Resync(failed) : failed);

            return grouped ? Warned(replaced, $"{loaded.Failure} All cards are shown.") : replaced;
        }

        // A board with the default lane alone has nothing to group by.
        var lanes = loaded.Lanes.Any(lane => !lane.IsDefault) ? loaded.Lanes : [];
        var previous = tab.QueryLanes?.Assignment;
        var kept = previous is not null && previous.Lanes.SequenceEqual(lanes) ? previous : null;
        var next = tab with
        {
            QueryLanes = new QueryLaneState(QueryLanePhase.Loaded) { Lanes = lanes, Assignment = kept },
        };

        if (lanes.Count > 0 || !grouped)
        {
            return ViewReducer.Replace(state, next);
        }

        var ungrouped = ColumnsNavigation.Resync(
            next with { Swimlane = SwimlaneKind.None, Lane = null, StackLanes = false });

        return ViewReducer.Replace(state, ungrouped) with { Message = NoQueryLanesText };
    }

    /// <summary>
    /// The lane of each card arrived. The first answer shows the first lane; a later one follows the selected card to
    /// its new lane. A reply to a match that is no longer the one in flight changes nothing.
    /// </summary>
    internal static AppState Matched(AppState state, QueryLanesMatched matched)
    {
        if (ViewReducer.Find(state.Session.Tabs, matched.Tab) is not { QueryLanes: { } lanes } tab
            || !ReferenceEquals(lanes.MatchingRows, matched.Rows))
        {
            return state;
        }

        var matchedRows = lanes.Outdated ? null : matched.Rows;
        var done = lanes with { MatchedRows = matchedRows, MatchingRows = null, Outdated = false };

        if (matched.Failure is not null)
        {
            var kept = ViewReducer.Replace(state, tab with { QueryLanes = done });
            var left = lanes.Assignment is null ? " All cards are shown." : string.Empty;

            return tab.Swimlane == SwimlaneKind.Queries ? Warned(kept, $"{matched.Failure}{left}") : kept;
        }

        var assignment = new QueryAssignment(lanes.Lanes, matched.LaneOfIssue);
        var same = lanes.Assignment is { } previous && previous.SameAs(assignment);
        var next = same ? tab with { QueryLanes = done } : Regrouped(tab, done with { Assignment = assignment });
        var stored = ViewReducer.Replace(state, next);

        if (tab.Swimlane != SwimlaneKind.Queries)
        {
            return stored;
        }

        // Every refresh matches again: a refused lane is said when the lanes change, not each time.
        if (matched.Warning is not null && !same)
        {
            return Warned(stored, matched.Warning);
        }

        return lanes.Assignment is null
            ? stored with { Message = BoardViewOptions.GroupedText(next) }
            : stored;
    }

    private static TabState Regrouped(TabState tab, QueryLaneState lanes)
    {
        if (tab.Swimlane != SwimlaneKind.Queries)
        {
            return tab with { QueryLanes = lanes };
        }

        // The first answer keeps the lane restored with the tab; without one the first lane is shown.
        if (tab.QueryLanes?.Assignment is null)
        {
            return ColumnsNavigation.Resync(tab with { QueryLanes = lanes });
        }

        var assignment = lanes.Assignment!;
        var lane = tab.SelectedKey is { } selected ? LaneOf(tab, assignment, selected) : tab.Lane;

        // Marks and the visual anchor on cards that are no longer shown go.
        var anchored = tab.VisualAnchor is { } anchor && LaneOf(tab, assignment, anchor) == lane;
        var moved = tab with
        {
            QueryLanes = lanes,
            Lane = lane,
            Marks = [.. tab.Marks.Where(key => LaneOf(tab, assignment, key) == lane)],
            VisualAnchor = anchored ? tab.VisualAnchor : null,
        };

        return ColumnsNavigation.Settle(moved);
    }

    // A sub-task listed under an expanded card is not a loaded row: it is in the lane of that card.
    private static string LaneOf(TabState tab, QueryAssignment assignment, string key)
    {
        if (tab.Rows.Any(row => row.Key == key))
        {
            return assignment.LaneKeyOf(key);
        }

        var parent = tab.Rows.FirstOrDefault(row => row.Subtasks.Any(subtask => subtask.Key == key));

        return assignment.LaneKeyOf(parent?.Key ?? key);
    }

    private static bool NeedsMatch(AppState state, TabState tab, QueryLaneState lanes)
    {
        // A running write has shown its change before Jira has it, so the match waits for the answer.
        return lanes is { Phase: QueryLanePhase.Loaded, Offered: true, MatchingRows: null }
            && tab.Load is not Loading
            && tab.Rows.Count > 0
            && !ReferenceEquals(tab.Rows, lanes.MatchedRows)
            && state.Session.Operations.Count == 0;
    }

    private static (AppState State, Effect Effect) Load(AppState state, TabState tab)
    {
        var previous = tab.QueryLanes ?? new QueryLaneState(QueryLanePhase.Loading);
        var loading = tab with { QueryLanes = previous with { Phase = QueryLanePhase.Loading, MatchingRows = null } };

        return (ViewReducer.Replace(state, loading), new LoadQueryLanesEffect(tab.Id, tab.Definition));
    }

    private static AppState Warned(AppState state, string text)
    {
        return state with { Message = text, MessageSeverity = StatusSeverity.Warning };
    }
}
