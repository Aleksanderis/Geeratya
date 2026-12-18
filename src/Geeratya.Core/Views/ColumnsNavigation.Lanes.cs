using Geeratya.Core.Boards;
using Geeratya.Core.Lists;
using Geeratya.Jira.Search.Models;

namespace Geeratya.Core.Views;

public static partial class ColumnsNavigation
{
    private static readonly BoardCursor _noCursor = new(0, [], [], 0);

    /// <summary>The key of the lane whose columns hold the cursor; empty without a grouping.</summary>
    public static string CurrentLaneKey(TabState tab)
    {
        return Swimlanes.Current(LanesOf(tab), tab.Lane)?.Key ?? string.Empty;
    }

    /// <summary>
    /// The columns of lane <paramref name="laneKey"/>: the current lane's through the tab's memo, another lane's
    /// (stacked lanes, #891) from a per-lane memo that is dropped when the rows change.
    /// </summary>
    public static IReadOnlyList<BoardColumnGroup> ColumnsOfLane(TabState tab, string laneKey)
    {
        return laneKey == CurrentLaneKey(tab) ? ColumnsOf(tab) : tab.Columns.GetLaneColumns(tab, laneKey, BuildOfRows);
    }

    /// <summary>
    /// The first row of each card of a stacked lane's column drawn <paramref name="cellWidth"/> cells wide, and the rows
    /// of the column last, as the layout measured them (<see cref="ColumnsMemo"/>).
    /// </summary>
    public static IReadOnlyList<int> CardTops(TabState tab, string laneKey, int column, int cellWidth)
    {
        ColumnsOfLane(tab, laneKey);

        return tab.Columns.GetCardTops(tab, laneKey, column, cellWidth, ViewOf(tab));
    }

    /// <summary>
    /// The cursor to draw lane <paramref name="region"/> with in a body of <paramref name="viewWidth"/> cells. The
    /// current lane's is the tab's; another lane keeps its own selected cards (<see cref="TabState.LaneCursors"/>)
    /// but follows the current lane's column, so every lane shows the same window of columns.
    /// </summary>
    public static BoardCursor CursorOfLane(
        TabState tab,
        LaneRegion region,
        IReadOnlyList<BoardColumnGroup> columns,
        int viewWidth)
    {
        var view = ViewOf(tab) with { Width = viewWidth };

        if (region.Key == CurrentLaneKey(tab))
        {
            return BoardMotion.Resolve(columns, tab.Cursor, tab.SelectedKey, view);
        }

        var seed = tab.LaneCursors.GetValueOrDefault(region.Key) ?? _noCursor;

        return BoardMotion.Resolve(columns, seed with { Column = tab.Cursor?.Column ?? 0 }, null, view);
    }

    /// <summary>
    /// Makes lane <paramref name="laneKey"/> the current one. With stacked lanes the lane keeps its own cursor (the
    /// one it had when it was left) and the column stays; otherwise the cursor goes to the first card of the lane.
    /// The marks are dropped either way (a card in several lanes, grouping by labels, would show them in each).
    /// </summary>
    public static TabState SwitchLane(TabState tab, string laneKey)
    {
        return laneKey == CurrentLaneKey(tab) ? tab : LaneRegions.Scrolled(Enter(tab, laneKey));
    }

    // SwitchLane without moving the stacked lanes: the caller places the cursor next and scrolls to that.
    private static TabState Enter(TabState tab, string laneKey)
    {
        var current = CurrentLaneKey(tab);

        if (laneKey == current)
        {
            return tab;
        }

        if (!LaneRegions.IsStacked(tab))
        {
            return Resync(tab with { Lane = laneKey });
        }

        var saved = new Dictionary<string, BoardCursor>(tab.LaneCursors);
        var keys = new Dictionary<string, string>(tab.LaneKeys);

        if (tab.Cursor is not null)
        {
            saved[current] = tab.Cursor;
        }

        if (SelectedIssue(tab) is { } selected)
        {
            keys[current] = selected.Key;
        }

        var next = tab with
        {
            Lane = laneKey,
            LaneCursors = saved,
            LaneKeys = keys,
            FoldedLanes = [.. tab.FoldedLanes.Where(key => key != laneKey)],
            Cursor = null,
            Marks = [],
            VisualAnchor = null,
        };
        var columns = ColumnsOf(next);
        var seed = saved.GetValueOrDefault(laneKey) ?? _noCursor;
        var column = tab.Cursor?.Column ?? 0;
        var cursor = BoardMotion.Resolve(columns, seed with { Column = column }, keys.GetValueOrDefault(laneKey), ViewOf(next));

        return Selecting(next, columns, cursor);
    }

    /// <summary>
    /// <c>j</c> below the last card of a column, or <c>k</c> above the first, with stacked lanes (#1136): the next or
    /// previous lane in lane order that is not folded and has a card, in the same column or, when that one is empty
    /// there, the nearest with cards (the left one of two, #1138), on its first (going down) or last card. The ends do
    /// not wrap. Null when the key stays in the lane, which it also does with marks (changing lanes would drop them)
    /// and with a card picked up for rank (it is dropped in its own column).
    /// </summary>
    private static TabState? CrossLane(TabState tab, IReadOnlyList<BoardColumnGroup> columns, ListMove move)
    {
        if (move is not (ListMove.Down or ListMove.Up) || !CrossesLanes(tab, columns))
        {
            return null;
        }

        var cursor = BoardMotion.Resolve(columns, tab.Cursor, tab.SelectedKey, ViewOf(tab));
        var down = move == ListMove.Down;
        var edge = down ? Math.Max(0, columns[cursor.Column].Rows.Count - 1) : 0;

        if (cursor.Card != edge)
        {
            return null;
        }

        var lanes = LanesOf(tab);
        var current = CurrentLaneKey(tab);
        var index = 0;

        while (index < lanes.Count - 1 && lanes[index].Key != current)
        {
            index++;
        }

        var step = down ? 1 : -1;

        for (var each = index + step; each >= 0 && each < lanes.Count; each += step)
        {
            var key = lanes[each].Key;

            if (!tab.FoldedLanes.Contains(key)
                && NearestColumn(ColumnsOfLane(tab, key), cursor.Column) is { } column)
            {
                return Landed(LaneRegions.Scrolled(tab) with { Cursor = cursor }, key, column, !down);
            }
        }

        return null;
    }

    /// <summary>
    /// <c>g g</c> and <c>G</c> with stacked lanes (#1141): the first card of the first open lane, or the last card of
    /// the last, in the column <c>j</c>/<c>k</c> would take, scrolled from that end of the board so <c>g g</c> shows
    /// the first lane header. Null when the key stays in the lane, as for <see cref="CrossLane"/> with marks or a card
    /// picked up for rank.
    /// </summary>
    private static TabState? BoardEnd(TabState tab, IReadOnlyList<BoardColumnGroup> columns, ListMove move)
    {
        if (move is not (ListMove.Top or ListMove.Bottom) || !CrossesLanes(tab, columns))
        {
            return null;
        }

        var cursor = BoardMotion.Resolve(columns, tab.Cursor, tab.SelectedKey, ViewOf(tab));
        var top = move == ListMove.Top;
        var lanes = LanesOf(tab);
        var ordered = top ? lanes : lanes.Reverse();

        foreach (var lane in ordered)
        {
            if (!LaneRegions.IsFolded(tab, lane.Key)
                && NearestColumn(ColumnsOfLane(tab, lane.Key), cursor.Column) is { } column)
            {
                // The document clamps the scroll: from its far end it moves only as far as the card needs.
                var scroll = top ? 0 : int.MaxValue;

                return Landed(tab with { Cursor = cursor, LaneScroll = scroll }, lane.Key, column, !top);
            }
        }

        return null;
    }

    // Marks would be dropped by changing lanes, and a card picked up for rank is dropped in its own column.
    private static bool CrossesLanes(TabState tab, IReadOnlyList<BoardColumnGroup> columns)
    {
        return tab.Marks.Count == 0 && tab.RankPickup is null && columns.Count > 0 && LaneRegions.IsStacked(tab);
    }

    // Enters the lane and puts the cursor on the first or last card of the column.
    private static TabState Landed(TabState tab, string laneKey, int column, bool last)
    {
        var entered = Enter(tab, laneKey);
        var shown = ColumnsOf(entered);
        var hit = new BoardHit(column, last ? shown[column].Rows.Count - 1 : 0);
        var cursor = BoardMotion.Place(shown, entered.Cursor, entered.SelectedKey, hit, ViewOf(entered));

        return Follow(entered, shown, cursor);
    }

    /// <summary>The column with cards nearest to <paramref name="wanted"/>, the left one of two; null when none has.</summary>
    private static int? NearestColumn(IReadOnlyList<BoardColumnGroup> columns, int wanted)
    {
        for (var distance = 0; distance <= wanted || wanted + distance < columns.Count; distance++)
        {
            if (HasCards(columns, wanted - distance))
            {
                return wanted - distance;
            }

            if (HasCards(columns, wanted + distance))
            {
                return wanted + distance;
            }
        }

        return null;
    }

    private static bool HasCards(IReadOnlyList<BoardColumnGroup> columns, int column)
    {
        return column >= 0 && column < columns.Count && columns[column].Rows.Count > 0;
    }

    /// <summary>
    /// Settles the current lane's cursor and the scroll after another lane was folded or unfolded; the cursors kept for
    /// the other lanes stay.
    /// </summary>
    public static TabState Settle(TabState tab)
    {
        var columns = ColumnsOf(tab);
        var cursor = BoardMotion.Resolve(columns, tab.Cursor, tab.SelectedKey, ViewOf(tab));

        return Follow(tab, columns, cursor);
    }

    /// <summary>
    /// Settles the cursor for the room the tab's board has now (stacking was switched) and forgets the cursors kept
    /// for the other lanes and the lane scroll.
    /// </summary>
    public static TabState Refit(TabState tab)
    {
        var columns = ColumnsOf(tab);
        var cursor = BoardMotion.Resolve(columns, tab.Cursor, tab.SelectedKey, ViewOf(tab));

        var cleared = tab with
        {
            LaneCursors = TabState.EmptyLaneCursors,
            LaneKeys = TabState.EmptyLaneKeys,
            LaneScroll = 0,
        };

        return Follow(cleared, columns, cursor);
    }

    /// <summary>
    /// The key of the open lane that lists the card <paramref name="key"/> (stacked lanes only), null when the
    /// lanes are not stacked or no open lane has it.
    /// </summary>
    private static string? LaneShowing(TabState tab, string key)
    {
        if (!LaneRegions.IsStacked(tab))
        {
            return null;
        }

        var current = CurrentLaneKey(tab);

        if (ColumnsOfLane(tab, current).Any(column => HasKey(column.Rows, key)))
        {
            return current;
        }

        foreach (var region in LaneRegions.Regions(tab).Where(region => !region.Folded))
        {
            if (ColumnsOfLane(tab, region.Key).Any(column => HasKey(column.Rows, key)))
            {
                return region.Key;
            }
        }

        return null;
    }

    private static bool HasKey(IReadOnlyList<IssueSummary> rows, string key)
    {
        return IndexOfKey(rows, key) >= 0;
    }
}
