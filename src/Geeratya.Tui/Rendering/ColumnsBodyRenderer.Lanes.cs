using Geeratya.Core.Boards;
using Geeratya.Core.State;
using Geeratya.Core.Text;
using Geeratya.Core.Views;

namespace Geeratya.Tui.Rendering;

public sealed partial class ColumnsBodyRenderer
{
    /// <summary>
    /// The lane strip (#874): every lane as <c>▾ Name n</c> (the one whose columns show, bold) or <c>▸ Name n</c>
    /// (muted), cut around the current one when they do not all fit, with <c>‹</c> and <c>›</c> for the hidden ones.
    /// The cells are those <see cref="LaneStrip.Layout"/> gives, which the mouse uses too.
    /// </summary>
    private static StyledLine LaneStripLine(TabState tab, int width)
    {
        var layout = LaneStrip.Layout(ColumnsNavigation.LanesOf(tab), tab.Lane, width);
        var spans = new List<StyledSpan>();
        var column = 0;

        if (layout.MoreLeft)
        {
            spans.Add(new StyledSpan($"{HiddenLeftMark} ", TextRole.Muted));
            column = 2;
        }

        foreach (var chip in layout.Chips)
        {
            if (chip.Start > column)
            {
                spans.Add(new StyledSpan(new string(' ', chip.Start - column), TextRole.Body));
            }

            spans.Add(new StyledSpan(chip.Text, chip.Current ? TextRole.Heading : TextRole.Muted));
            column = chip.End;
        }

        if (layout.MoreRight && column < width)
        {
            spans.Add(new StyledSpan(new string(' ', width - 1 - column), TextRole.Body));
            spans.Add(new StyledSpan(HiddenRightMark, TextRole.Muted));
        }

        return new StyledLine(spans);
    }

    /// <summary>
    /// Stacked lanes (#891, #1138): every lane is a header row (<c>▾ Name n</c>, <c>▸</c> when folded to the header
    /// alone, #893; see <see cref="LaneHeaderLine"/>) and its own framed columns as tall as its cards, with a blank row
    /// between lanes. Only the rows on screen (<paramref name="layout"/>) are composed, and the body is padded to
    /// <paramref name="height"/> so a host that reports another height than the tab's never gets a short frame.
    /// </summary>
    private static void AddStackedLanes(
        List<StyledLine> lines,
        AppState state,
        TabState tab,
        LaneLayout layout,
        BodyContext context,
        FlashCards? flash,
        int width,
        int height)
    {
        var current = ColumnsNavigation.CurrentLaneKey(tab);
        var lanes = ColumnsNavigation.LanesOf(tab);
        var busy = BusyMarks.Keys(state);
        var glyphs = Glyphs.For(context.Glyphs);
        var bottom = Math.Min(layout.Body, height);

        for (var index = 0; index < layout.Regions.Count; index++)
        {
            var region = layout.Regions[index];

            if (region.Top >= bottom)
            {
                break;
            }

            if (!layout.Shows(region))
            {
                continue;
            }

            // The blank row between this lane and the one above it.
            AddBlankLines(lines, Math.Max(region.Top, layout.Strip), width);

            if (region.Top >= layout.Strip)
            {
                lines.Add(LaneHeaderLine(lanes[index], region.Key == current, region.Folded, width));
            }

            if (region.Folded)
            {
                continue;
            }

            var from = Math.Max(0, layout.Strip - region.BoardTop);
            var to = Math.Min(region.BoardBodyRows, bottom - region.BoardTop);

            if (from >= to)
            {
                continue;
            }

            var drawing = LaneDrawing(tab, region, busy, glyphs, width, from, to);

            AddBoard(lines, tab, drawing, flash, from, to);
        }

        AddBlankLines(lines, height, width);
    }

    /// <summary>What a stacked lane's board rows from <paramref name="from"/> to <paramref name="to"/> draw.</summary>
    private static BoardDrawing LaneDrawing(
        TabState tab,
        LaneRegion region,
        HashSet<string> busy,
        Glyphs glyphs,
        int width,
        int from,
        int to)
    {
        var source = ColumnsNavigation.ColumnsOfLane(tab, region.Key);
        var cursor = ColumnsNavigation.CursorOfLane(tab, region, source, width);
        var window = BoardWindows.For(source.Count, cursor.Column, width);
        var placements = new List<IReadOnlyList<PlacedCard>>(window.Count);

        for (var position = 0; position < window.Count; position++)
        {
            var column = window.First + position;
            var cell = window.CellWidth(position);

            if (region.Compact)
            {
                placements.Add([]);

                continue;
            }

            var tops = ColumnsNavigation.CardTops(tab, region.Key, column, cell);

            placements.Add(BoardColumnLayout.Slice(
                source[column],
                cell,
                tops,
                Math.Max(0, from - BoardCards.TopRows),
                to - BoardCards.TopRows));
        }

        return new BoardDrawing(
            BusyMarks.Mark(source, busy, glyphs),
            cursor,
            window,
            placements,
            width,
            region.Area.CardRows,
            region.Compact,
            region.Key == ColumnsNavigation.CurrentLaneKey(tab));
    }

    private static void AddBlankLines(List<StyledLine> lines, int count, int width)
    {
        while (lines.Count < count)
        {
            lines.Add(new StyledLine([new StyledSpan(new string(' ', width), TextRole.Body)]));
        }
    }

    /// <summary>
    /// A lane header: the bold label and a rule to the right edge (#1136). The current lane has the accent role and
    /// a double rule, so it stays distinct without colour; the others a plain bold label and a light rule.
    /// </summary>
    private static StyledLine LaneHeaderLine(SwimlaneLane lane, bool current, bool folded, int width)
    {
        var label = DisplayWidth.Fit(LaneStrip.HeaderLabel(lane, folded), width);
        var spans = new List<StyledSpan> { new(label, current ? TextRole.Heading : TextRole.Strong) };
        var rule = width - TextWidth.Of(label) - 1;

        if (rule > 0)
        {
            var mark = current ? CurrentLaneRule : LaneRule;

            spans.Add(new StyledSpan(" ", TextRole.Body));
            spans.Add(new StyledSpan(new string(mark, rule), current ? TextRole.Heading : TextRole.Border));
        }

        return StyledLines.Fit(new StyledLine(spans), width, TextRole.Body);
    }

    /// <summary>The cursor as drawn: no card selected, for a lane that does not hold the cursor.</summary>
    private static BoardCursor Unselected(BoardCursor cursor, bool focused)
    {
        return focused ? cursor : cursor with { Cards = [.. cursor.Cards.Select(static _ => -1)] };
    }
}
