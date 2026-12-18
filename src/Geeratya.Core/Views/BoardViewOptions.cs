using Geeratya.Core.Boards;
using Geeratya.Core.State;
using Geeratya.Jira.Boards.Models;

namespace Geeratya.Core.Views;

/// <summary>
/// The view options of a board tab (#192): quick filters (<c>view.quick-filter</c>, <c>:quickfilter</c>), which
/// narrow the board source with JQL and load it again, and swimlanes (<c>view.swimlane</c>, <c>]]</c> and
/// <c>[[</c>), which only choose what the columns layout shows of the rows already loaded. Both belong to the tab.
/// </summary>
public static class BoardViewOptions
{
    public const string NoBoardText = "Quick filters and swimlanes belong to a board view.";
    public const string NoFiltersText = "This board has no quick filters.";
    public const string FiltersLoadingText = "Loading the quick filters...";
    public const string FiltersLoadingCommandText = "Loading the quick filters: run the command again in a moment.";
    public const string NoColumnsText = "Swimlanes need the columns layout of a board (<space>l).";
    public const string FilterUsage = "Usage: :quickfilter [off|<name>|<number>]";
    public const string NoLanesText = "No lanes: the board has no issues.";

    /// <summary>The refusal of <c>view.swimlane-stack</c> without a grouping.</summary>
    public const string NoGroupingText = "Turn swimlanes on first (<space>vs), then stack the lanes.";

    private const string LaneKeysText = "]] and [[ change the lane";

    private static readonly IReadOnlyList<Effect> _noEffects = [];

    /// <summary><c>view.quick-filter</c>: switches to the next filter alone; after the last, all are off.</summary>
    public static ReduceResult CycleFilter(AppState state)
    {
        if (Check(state) is not { } tab)
        {
            return Refused(state, NoBoardText);
        }

        if (!tab.QuickFiltersKnown)
        {
            return LoadFilters(state, tab, true);
        }

        if (tab.QuickFilters.Count == 0)
        {
            return Refused(state, NoFiltersText);
        }

        var next = NextAlone(tab);

        return Apply(state, tab, next is null ? [] : [next.Id]);
    }

    /// <summary>
    /// <c>:quickfilter</c>: without an argument lists the filters, <c>off</c> clears them, a name or a 1-based number
    /// switches that filter on or off (several can be on; their clauses are joined with AND).
    /// </summary>
    public static ReduceResult FilterCommand(AppState state, string argument)
    {
        if (Check(state) is not { } tab)
        {
            return Refused(state, NoBoardText);
        }

        if (!tab.QuickFiltersKnown)
        {
            return LoadFilters(state, tab, false);
        }

        if (tab.QuickFilters.Count == 0)
        {
            return Refused(state, NoFiltersText);
        }

        if (argument.Length == 0)
        {
            return Refused(state, Describe(tab));
        }

        if (argument is "off" or "none" or "clear")
        {
            return Apply(state, tab, []);
        }

        if (Find(tab, argument) is not { } found)
        {
            return Refused(state, $"No quick filter \"{argument}\". {FilterUsage}");
        }

        var active = tab.ActiveQuickFilters.Contains(found.Id)
            ? tab.ActiveQuickFilters.Where(id => id != found.Id).ToArray()
            : [.. tab.ActiveQuickFilters, found.Id];

        return Apply(state, tab, active);
    }

    /// <summary>The names of the switched-on filters, for the header; empty when none is on.</summary>
    public static IReadOnlyList<string> ActiveNames(TabState tab)
    {
        return
        [
            .. tab.QuickFilters
                .Where(filter => tab.ActiveQuickFilters.Contains(filter.Id))
                .Select(filter => filter.Name),
        ];
    }

    /// <summary>
    /// What the header says about the options: <c>Filter: A + B</c> and <c>Lane 2/5: Name</c>, separated by
    /// <paramref name="separator"/>; empty when none is in use.
    /// </summary>
    public static string Summary(TabState tab, string separator)
    {
        var parts = new List<string>();
        var names = ActiveNames(tab);

        if (names.Count > 0)
        {
            parts.Add($"Filter: {string.Join(" + ", names)}");
        }

        if (tab.Swimlane != SwimlaneKind.None && tab.Definition.Layout == ViewLayout.Columns)
        {
            if (LaneLabel(tab) is { } label)
            {
                parts.Add(label);
            }
        }

        return string.Join(separator, parts);
    }

    /// <summary>The <c>Lane n/N: Name</c> text of the current lane, null without swimlanes or a lane.</summary>
    public static string? LaneLabel(TabState tab)
    {
        if (tab.Swimlane == SwimlaneKind.None || tab.Definition.Layout != ViewLayout.Columns)
        {
            return null;
        }

        var lanes = ColumnsNavigation.LanesOf(tab);

        if (Swimlanes.Current(lanes, tab.Lane) is not { } lane)
        {
            return null;
        }

        return $"Lane {lanes.ToList().IndexOf(lane) + 1}/{lanes.Count}: {lane.Name}";
    }

    /// <summary>
    /// <c>view.swimlane</c>: the next grouping (none, assignee, epic, labels, sub-task parent, components, fix
    /// versions, and queries when the board has query lanes); the first lane is shown.
    /// </summary>
    public static ReduceResult CycleSwimlane(AppState state)
    {
        if (Check(state) is not { } tab)
        {
            return Refused(state, NoBoardText);
        }

        if (tab.Definition.Layout != ViewLayout.Columns)
        {
            return Refused(state, NoColumnsText);
        }

        return Group(state, tab, Swimlanes.Next(tab.Swimlane, tab.QueryLanes is { Offered: true }));
    }

    /// <summary>
    /// Groups the lanes of <paramref name="tab"/> by <paramref name="kind"/>, shows the first lane and drops the
    /// folds and lane cursors. A grouping that reads a field the rows were not loaded with (components, fix versions)
    /// loads the board again with that field (#1115), which costs no request per card; query lanes are read and
    /// matched afterwards (<see cref="QueryLaneReducer.Follow"/>).
    /// </summary>
    internal static ReduceResult Group(AppState state, TabState tab, SwimlaneKind kind)
    {
        var needed = Swimlanes.FieldIdOf(kind);
        var reload = needed is not null && needed != Swimlanes.FieldIdOf(tab.Swimlane);
        var grouped = ColumnsNavigation.Resync(
            tab with
            {
                Swimlane = kind,
                Lane = null,
                StackLanes = tab.StackLanes && kind != SwimlaneKind.None,
                FoldedLanes = [],
                LaneCursors = TabState.EmptyLaneCursors,
                LaneKeys = TabState.EmptyLaneKeys,
                QueryLanes = tab.QueryLanes?.ToMatchAgain(),
            });

        if (!reload)
        {
            return new ReduceResult(ViewReducer.Replace(state, grouped) with { Message = GroupedText(grouped) }, _noEffects);
        }

        var effects = new List<Effect>();
        var reloaded = ViewReducer.Reopen(state, grouped, effects);

        return new ReduceResult(
            reloaded with { Message = $"Swimlanes by {Swimlanes.Label(kind)}: loading the board..." },
            effects);
    }

    /// <summary>What the status line says once the tab is grouped.</summary>
    internal static string GroupedText(TabState tab)
    {
        if (tab.Swimlane == SwimlaneKind.None)
        {
            return "Swimlanes off.";
        }

        if (tab.Swimlane == SwimlaneKind.Queries && tab.QueryLanes?.Assignment is null)
        {
            return QueryLaneReducer.WaitingText(tab);
        }

        var count = ColumnsNavigation.LanesOf(tab).Count;
        var noun = count == 1 ? "lane" : "lanes";

        return $"Swimlanes by {Swimlanes.Label(tab.Swimlane)}: {count} {noun} ({LaneKeysText}).";
    }

    /// <summary>
    /// <c>view.swimlane-stack</c>: opens the columns of every lane, stacked in one scroll, or goes back to the one
    /// current lane (#891). Needs a grouping, and says so when there is none.
    /// </summary>
    public static ReduceResult ToggleStackedLanes(AppState state)
    {
        if (Check(state) is not { } tab)
        {
            return Refused(state, NoBoardText);
        }

        if (tab.Definition.Layout != ViewLayout.Columns)
        {
            return Refused(state, NoColumnsText);
        }

        if (tab.Swimlane == SwimlaneKind.None)
        {
            return Refused(state, NoGroupingText);
        }

        var toggled = ColumnsNavigation.Refit(tab with { StackLanes = !tab.StackLanes });
        var stacked = LaneRegions.IsStacked(toggled);
        var text = StackedText(toggled, stacked);

        return new ReduceResult(ViewReducer.Replace(state, toggled) with { Message = text }, _noEffects);
    }

    /// <summary>
    /// <c>]]</c> and <c>[[</c> in the columns layout: the next or previous lane, wrapping around. Null when the tab
    /// shows no lanes, so the caller goes on with what the key does elsewhere.
    /// </summary>
    public static ReduceResult? StepLane(AppState state, int direction)
    {
        var tab = state.Session.Active is { } id ? ViewReducer.Find(state.Session.Tabs, id) : null;

        if (tab is not { Swimlane: not SwimlaneKind.None, Definition.Layout: ViewLayout.Columns, Detail.Count: 0 })
        {
            return null;
        }

        if (Swimlanes.Step(ColumnsNavigation.LanesOf(tab), tab.Lane, direction) is not { } lane)
        {
            var waiting = tab.Swimlane == SwimlaneKind.Queries && tab.QueryLanes?.Assignment is null;

            return Refused(state, waiting ? QueryLaneReducer.WaitingText(tab) : NoLanesText);
        }

        var moved = ColumnsNavigation.SwitchLane(tab, lane.Key);

        return new ReduceResult(ViewReducer.Replace(state, moved) with { Message = null }, _noEffects);
    }

    private static string StackedText(TabState tab, bool stacked)
    {
        if (!tab.StackLanes)
        {
            return "Lanes stacked off: one lane's columns at a time.";
        }

        if (!stacked)
        {
            return "Lanes stacked, but the window is too small for more than one lane at a time.";
        }

        var count = LaneRegions.Regions(tab).Count;

        return $"Lanes stacked: {count} lanes in one scroll ({LaneKeysText}).";
    }

    private static TabState? Check(AppState state)
    {
        var tab = state.Session.Active is { } id ? ViewReducer.Find(state.Session.Tabs, id) : null;

        return tab is not null && tab.Definition.Source.IsBoardBased() ? tab : null;
    }

    private static ReduceResult LoadFilters(AppState state, TabState tab, bool apply)
    {
        var effect = new LoadQuickFiltersEffect(tab.Id, tab.Definition, apply);
        var text = apply ? FiltersLoadingText : FiltersLoadingCommandText;

        return new ReduceResult(state with { Message = text }, [effect]);
    }

    private static ReduceResult Refused(AppState state, string text)
    {
        return new ReduceResult(state with { Message = text }, _noEffects);
    }

    private static QuickFilter? NextAlone(TabState tab)
    {
        if (tab.ActiveQuickFilters.Count == 0)
        {
            return tab.QuickFilters[0];
        }

        if (tab.ActiveQuickFilters is not [var only])
        {
            return null;
        }

        var index = tab.QuickFilters.ToList().FindIndex(filter => filter.Id == only);

        return index >= 0 && index + 1 < tab.QuickFilters.Count ? tab.QuickFilters[index + 1] : null;
    }

    private static QuickFilter? Find(TabState tab, string argument)
    {
        if (int.TryParse(argument, out var number))
        {
            return number >= 1 && number <= tab.QuickFilters.Count ? tab.QuickFilters[number - 1] : null;
        }

        return tab.QuickFilters.FirstOrDefault(
            filter => string.Equals(filter.Name, argument, StringComparison.OrdinalIgnoreCase));
    }

    private static string Describe(TabState tab)
    {
        var parts = tab.QuickFilters.Select((filter, index) => Entry(tab, filter, index));

        return $"Quick filters: {string.Join(", ", parts)}. {FilterUsage}";
    }

    private static string Entry(TabState tab, QuickFilter filter, int index)
    {
        var on = tab.ActiveQuickFilters.Contains(filter.Id) ? " (on)" : string.Empty;

        return $"{index + 1} {filter.Name}{on}";
    }

    private static ReduceResult Apply(AppState state, TabState tab, IReadOnlyList<long> active)
    {
        var changed = tab with { ActiveQuickFilters = active, Lane = null };
        var effects = new List<Effect>();
        var reloaded = ViewReducer.Reopen(state, changed, effects);
        var names = ActiveNames(changed);
        var text = names.Count == 0 ? "Quick filters off." : $"Quick filter: {string.Join(" + ", names)}.";

        return new ReduceResult(reloaded with { Message = text }, effects);
    }
}
