using Geeratya.Core.Lists;
using Geeratya.Core.Views;

namespace Geeratya.Core.Boards;

/// <summary>
/// The document of stacked lanes (#1138): the height of every lane and the rows scrolled off, so the card under the
/// cursor shows with up to <see cref="ListMotion.ScrollOff"/> cards of its column around it, the lane header and column
/// titles included when those reach the lane's first card. Pure.
/// </summary>
public static class LaneDocument
{
    /// <summary>The layout of the stacked lanes of <paramref name="tab"/> in a body of <paramref name="body"/> rows.</summary>
    public static LaneLayout Layout(TabState tab, int width, int body)
    {
        var lanes = ColumnsNavigation.LanesOf(tab);
        var view = ColumnsNavigation.ViewOf(tab);
        var current = ColumnsNavigation.CurrentLaneKey(tab);
        var columns = ColumnsNavigation.ColumnsOf(tab);
        var cursor = BoardMotion.Resolve(columns, tab.Cursor, tab.SelectedKey, view);
        var folds = new HashSet<string>(tab.FoldedLanes, StringComparer.Ordinal);
        var regions = new LaneRegion[lanes.Count];
        var top = 0;
        var focus = 0;

        for (var index = 0; index < lanes.Count; index++)
        {
            var key = lanes[index].Key;
            var folded = key != current && folds.Contains(key);
            var rows = LaneRegions.HeaderRows;

            if (!folded)
            {
                rows += BoardCards.TopRows + ContentRows(tab, key, cursor.Column, width, view) + BoardCards.FrameRows;
            }

            if (key == current)
            {
                focus = index;
            }

            regions[index] = new LaneRegion(key, top, rows, true, folded, view.Compact);
            top += rows + LaneRegions.GapRows;
        }

        var total = top - LaneRegions.GapRows;
        var strip = total > body ? LaneStrip.Rows : 0;
        var screen = body - strip;
        var scroll = 0;

        if (strip > 0)
        {
            var span = Span(tab, regions[focus], columns, cursor, width, view, screen);
            scroll = Math.Max(Math.Min(tab.LaneScroll, span.Top), span.Bottom - screen);
            scroll = Math.Clamp(Math.Min(scroll, span.Top), 0, total - screen);
        }

        for (var index = 0; index < regions.Length; index++)
        {
            regions[index] = regions[index] with { Top = regions[index].Top + strip - scroll };
        }

        return new LaneLayout(regions, strip, body, scroll);
    }

    /// <summary>The rows of a lane's card area: its longest drawn column, at least the row that says it is empty.</summary>
    private static int ContentRows(TabState tab, string laneKey, int selectedColumn, int width, BoardViewport view)
    {
        var count = ColumnsNavigation.ColumnsOfLane(tab, laneKey).Count;
        var window = BoardWindows.For(count, selectedColumn, width);
        var rows = 1;

        if (width <= 0)
        {
            for (var column = 0; column < count; column++)
            {
                rows = Math.Max(rows, tab.Columns.GetCardTops(tab, laneKey, column, 0, view)[^1]);
            }

            return rows;
        }

        for (var position = 0; position < window.Count; position++)
        {
            var tops = tab.Columns.GetCardTops(tab, laneKey, window.First + position, window.CellWidth(position), view);
            rows = Math.Max(rows, tops[^1]);
        }

        return rows;
    }

    /// <summary>
    /// The document rows that must show: the selected card with as much context as fits <paramref name="screen"/>,
    /// down to the card alone.
    /// </summary>
    private static RowSpan Span(
        TabState tab,
        LaneRegion region,
        IReadOnlyList<BoardColumnGroup> columns,
        BoardCursor cursor,
        int width,
        BoardViewport view,
        int screen)
    {
        var content = region.Top + LaneRegions.HeaderRows + BoardCards.TopRows;

        if (columns.Count == 0 || columns[cursor.Column].Rows.Count == 0)
        {
            return new RowSpan(region.Top, content + 1);
        }

        var window = BoardWindows.For(columns.Count, cursor.Column, width);
        var cell = width <= 0 ? 0 : window.CellWidth(Math.Clamp(cursor.Column - window.First, 0, window.Count - 1));
        var tops = tab.Columns.GetCardTops(tab, region.Key, cursor.Column, cell, view);
        var last = tops.Count - 2;
        var selected = Math.Clamp(cursor.Card, 0, last);

        // A card the pointer placed keeps its place: no context, not even the lane header.
        for (var context = tab.PointerCursor ? -1 : ListMotion.ScrollOff; context >= 0; context--)
        {
            var from = Math.Max(0, selected - context);
            var to = Math.Min(last, selected + context);
            var top = from == 0 ? region.Top : content + tops[from];

            // Below the last card of the column comes at least one more row of the lane (the frame goes on).
            var bottom = content + tops[to + 1] + (to == last ? 1 : 0);

            if (bottom - top <= screen)
            {
                return new RowSpan(top, bottom);
            }
        }

        var card = content + tops[selected];

        return new RowSpan(card, Math.Min(content + tops[selected + 1], card + screen));
    }

    private readonly record struct RowSpan(int Top, int Bottom);
}
