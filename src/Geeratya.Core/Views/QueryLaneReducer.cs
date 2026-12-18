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

        var done = lanes with { MatchedRows = matched.Rows, MatchingRows = null };

        if (matched.Failure is not null)
        {
            var kept = ViewReducer.Replace(state, tab with { QueryLanes = done });
            var left = lanes.Assignment is null ? " All cards are shown." : string.Empty;

            return tab.Swimlane == SwimlaneKind.Queries ? Warned(kept, $"{matched.Failure}{left}") : kept;
        }

        var assignment = new QueryAssignment(lanes.Lanes, matched.LaneOfIssue);
        var next = lanes.Assignment is { } previous && previous.SameAs(assignment)
            ? tab with { QueryLanes = done }
            : Regrouped(tab, done with { Assignment = assignment });
        var stored = ViewReducer.Replace(state, next);

        if (tab.Swimlane != SwimlaneKind.Queries)
        {
            return stored;
        }

        if (matched.Warning is not null)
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

        if (tab.QueryLanes?.Assignment is null)
        {
            return ColumnsNavigation.Resync(tab with { QueryLanes = lanes, Lane = null });
        }

        var lane = tab.SelectedKey is { } selected ? lanes.Assignment!.LaneKeyOf(selected) : tab.Lane;

        return ColumnsNavigation.Settle(tab with { QueryLanes = lanes, Lane = lane });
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
