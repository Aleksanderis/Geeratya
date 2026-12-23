using Geeratya.Core.Boards;
using Geeratya.Core.Flash;
using Geeratya.Core.Keymap;
using Geeratya.Core.Lists;
using Geeratya.Core.State;
using Geeratya.Core.Text;
using Geeratya.Core.Views;

namespace Geeratya.Tui.Rendering;

/// <summary>
/// The body of the active tab in the columns layout (<c>docs/internal/ux-screens.md</c>, "Columns layout"): the title with
/// the count, one header per board column and then only the cards in the viewport of each drawn column. Columns that
/// do not fit are left out around the selected one. Only the visible cards are drawn, never all the loaded ones.
/// </summary>
public sealed partial class ColumnsBodyRenderer : IBodyRenderer
{
    private const string NoCardsText = "no issues";
    private const string NoSprintText = "No active sprint on this board.";
    private const string HiddenLeftMark = "‹";
    private const string HiddenRightMark = "›";
    private const string MarkedMark = "*";
    private const string Blank = " ";
    private const int Margin = BoardCards.CardMargin;
    private const int ChildIndent = BoardCards.ChildIndent;

    private const int MinimumBoxWidth = BoardCards.MinimumBoxWidth;
    private const string ParentMark = "↑";
    private const string Vertical = "│";
    private const char HorizontalChar = '─';
    private const char LaneRule = HorizontalChar;
    private const char CurrentLaneRule = '═';

    public bool AppliesTo(AppState state)
    {
        var tab = ListBodyRenderer.ActiveTab(state);

        return state.Mode != InputMode.Help && tab is { Definition.Layout: ViewLayout.Columns };
    }

    public IReadOnlyList<StyledLine> Render(AppState state, BodyContext context, int width, int height)
    {
        var tab = ListBodyRenderer.ActiveTab(state)!;

        var flash = FlashCardsOf(state, tab, width, height);

        if (!LaneStrip.IsShown(tab) || height <= LaneStrip.Rows)
        {
            return RenderBoard(state, tab, LaneRegions.FocusRegion(tab), context, flash, width, height);
        }

        var layout = LaneRegions.Layout(tab, width);
        var lines = new List<StyledLine>(height);

        if (layout.Strip > 0)
        {
            lines.Add(LaneStripLine(tab, width));
        }

        if (LaneRegions.IsStacked(tab))
        {
            AddStackedLanes(lines, state, tab, layout, context, flash, width, height);
        }
        else
        {
            lines.AddRange(
                RenderBoard(state, tab, layout.Regions[0], context, flash, width, height - LaneStrip.Rows));
        }

        return lines;
    }

    private static List<StyledLine> RenderBoard(
        AppState state,
        TabState tab,
        LaneRegion region,
        BodyContext context,
        FlashCards? flash,
        int width,
        int height)
    {
        var glyphs = Glyphs.For(context.Glyphs);
        var area = Math.Max(0, height - ListLayout.HeaderRows - ListLayout.FooterRows);
        var source = ColumnsNavigation.ColumnsOfLane(tab, region.Key);
        var columns = BusyMarks.Mark(source, BusyMarks.Keys(state), glyphs);
        var view = new BoardViewport(area, width, false, tab.PointerCursor);
        var cursor = BoardMotion.Resolve(columns, tab.Cursor, tab.SelectedKey, view);
        var window = BoardWindows.For(columns.Count, cursor.Column, width);

        if (tab.Rows.Count == 0 || columns.Count == 0)
        {
            return Message(tab, context, width, height, glyphs);
        }

        if (!FrameGrid.CanFrame(width, height))
        {
            return Bare(tab, columns, cursor, width, height);
        }

        var compact = BoardCards.IsCompact(area, ListLayout.HeaderRows);
        var cardRows = BoardCards.CardRows(area, ListLayout.HeaderRows);
        var placements = Placements(source, cursor, window, cardRows, compact);
        var drawing = new BoardDrawing(columns, cursor, window, placements, width, cardRows, compact, true);
        var lines = new List<StyledLine>(height);

        AddBoard(lines, tab, drawing, flash, 0, height);

        return lines;
    }

    /// <summary>
    /// Adds the rows of a framed board from <paramref name="from"/> up to <paramref name="to"/>: row 0 is the top edge
    /// with the column titles, the card rows follow and the last row closes the frames. Only the rows asked for are
    /// composed, so a tall stacked lane costs its rows on screen.
    /// </summary>
    private static void AddBoard(
        List<StyledLine> lines,
        TabState tab,
        BoardDrawing drawing,
        FlashCards? flash,
        int from,
        int to)
    {
        var marks = MarkSet.Of(tab.Marks);

        // The frame of three rows is enough: every row between the edges has the same border cells.
        var panes = Panes(drawing.Window, drawing.Width, 3);
        var focused = drawing.Focused ? drawing.Cursor.Column - drawing.Window.First : -1;
        var grid = new FrameGrid(drawing.Width, 3, panes, focused);
        var drawn = Unselected(drawing.Cursor, drawing.Focused);

        for (var row = from; row < to; row++)
        {
            if (row == 0)
            {
                lines.Add(
                    TopEdge(tab, drawing.Columns, drawing.Cursor, drawing.Window, grid, panes, drawing.Focused));

                continue;
            }

            if (row > drawing.CardRows)
            {
                lines.Add(new StyledLine(grid.Row(2, static (_, _) => [])));

                continue;
            }

            var card = row - BoardCards.TopRows;
            var spans = grid.Row(
                1,
                (start, length) => Cell(drawing, drawn, panes, start, length, card, marks, flash));

            lines.Add(new StyledLine(spans));
        }
    }

    private static List<IReadOnlyList<PlacedCard>> Placements(
        IReadOnlyList<BoardColumnGroup> columns,
        BoardCursor cursor,
        BoardWindow window,
        int cardRows,
        bool compact)
    {
        var placements = new List<IReadOnlyList<PlacedCard>>();

        for (var position = 0; position < window.Count; position++)
        {
            var column = window.First + position;

            placements.Add(compact
                ? []
                : BoardColumnLayout.Place(columns[column], cursor.Scrolls[column], window.CellWidth(position), cardRows));
        }

        return placements;
    }

    private static FlashCards? FlashCardsOf(AppState state, TabState tab, int width, int height)
    {
        if (state.FlashJump is not { Text.Length: > 0 } flash)
        {
            return null;
        }

        var labels = new Dictionary<string, FlashLabel>(StringComparer.Ordinal);

        foreach (var label in FlashBoardLabeler.Compute(tab, flash.Text, width, height))
        {
            labels[label.Key!] = label;
        }

        return labels.Count == 0 ? null : new FlashCards(labels, flash.Text);
    }

    /// <summary>The empty and loading states: the message lines inside the frame, the board title as the chip.</summary>
    private static List<StyledLine> Message(TabState tab, BodyContext context, int width, int height, Glyphs glyphs)
    {
        var lines = new List<StyledLine>();

        if (NoActiveSprint(tab))
        {
            lines.AddRange(StateBody.Empty(NoSprintText, NoSprintHint(context.Keymap)));
        }
        else
        {
            ListBodyRenderer.AddBodyMessage(lines, tab, context, glyphs);
        }

        var title = new List<StyledSpan> { new(tab.Definition.Title, TextRole.Heading) };

        return PaneFrame.Build(width, height, title, null, lines, []);
    }

    /// <summary>Below the size that gets a frame: the selected column as one-line cards under its title.</summary>
    private static List<StyledLine> Bare(
        TabState tab,
        IReadOnlyList<BoardColumnGroup> columns,
        BoardCursor cursor,
        int width,
        int height)
    {
        var group = columns[cursor.Column];
        var lines = new List<StyledLine> { StyledLine.Of(ColumnTitle(tab, group), TextRole.Heading) };
        var first = cursor.Scrolls[cursor.Column];

        for (var card = first; card < group.Rows.Count && lines.Count < height; card++)
        {
            var selected = card == cursor.Cards[cursor.Column];
            var role = selected ? TextRole.Selected : TextRole.Body;

            var issue = group.Rows[card];
            var fold = group.Folds.GetValueOrDefault(issue.Key);

            var room = width - RowMenuRoom.InCard(width);

            lines.Add(StyledLine.Of(CardText.Compact(issue, false, false, false, room, fold), role));
        }

        return lines;
    }

    /// <summary>The panes of the window: one box per drawn column, sharing the edge with the next.</summary>
    private static List<PaneRect> Panes(BoardWindow window, int width, int height)
    {
        var panes = new List<PaneRect>(window.Count);
        var column = 0;

        for (var position = 0; position < window.Count; position++)
        {
            var last = position == window.Count - 1;
            var right = last ? width - 1 : column + window.ColumnWidth(position);

            panes.Add(new PaneRect(0, column, height, right - column + 1));
            column = right;
        }

        return panes;
    }
}
