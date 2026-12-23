using Geeratya.Core.Boards;
using Geeratya.Core.Lists;
using Geeratya.Core.Text;
using Geeratya.Core.Views;

namespace Geeratya.Core.Flash;

/// <summary>
/// The flash jump labels of the columns layout: every card in view, in every column that is drawn, whose key or
/// summary (as the card shows it) contains the typed text gets a letter. The letter takes the cell before the type
/// name (the set mark), which no text match can cover, so it always fits. Nearest to the cursor first. Pure; the
/// measures are the ones <c>ColumnsBodyRenderer</c> draws with (<see cref="BoardCards"/>, <see cref="BoardWindows"/>).
/// </summary>
public static class FlashBoardLabeler
{
    private const int Margin = BoardCards.CardMargin;
    private const int Borders = 2;
    private const int Padding = 2;
    private const int MinimumBoxWidth = BoardCards.MinimumBoxWidth;
    private const int ChildIndent = BoardCards.ChildIndent;
    private const int KeyLineReserve = 4;

    /// <summary>The cells before the card text in a full card: the margin and the side border.</summary>
    public const int FullCardLabelColumn = Margin + 1;

    /// <summary>
    /// The labels for <paramref name="text"/> in a body of <paramref name="width"/> by <paramref name="height"/>.
    /// With stacked lanes (#891) every lane on screen is searched, the current lane's labels first so its cards get
    /// the first letters; a card scrolled off has no label.
    /// </summary>
    public static IReadOnlyList<FlashLabel> Compute(TabState tab, string text, int width, int height)
    {
        if (text.Length == 0 || tab.Rows.Count == 0)
        {
            return [];
        }

        var found = new List<FlashLabel>();
        var blocked = new HashSet<char>();
        var current = ColumnsNavigation.CurrentLaneKey(tab);

        var layout = LaneRegions.Layout(tab, width);
        var drawn = layout.Regions.Where(region => !region.Folded && layout.Shows(region));
        // A negative height is one the host has not reported: the tab's own body counts.
        var screen = new BoardRowRange(layout.Strip, height < 0 ? layout.Body : Math.Min(layout.Body, height));

        foreach (var region in drawn.OrderBy(region => region.Key == current ? 0 : 1))
        {
            found.AddRange(LabelsOf(tab, region, screen, text, width, blocked));
        }

        FlashLabeler.AssignLetters(found, blocked);

        return found;
    }

    private static List<FlashLabel> LabelsOf(
        TabState tab,
        LaneRegion region,
        BoardRowRange screen,
        string text,
        int width,
        HashSet<char> blocked)
    {
        var columns = ColumnsNavigation.ColumnsOfLane(tab, region.Key);
        var framed = region.HasHeader ? screen.To - screen.From : Math.Min(region.BoardBodyRows, screen.To - region.Top);

        if (columns.Count == 0 || !ListViewColumns.IsFramed(width, framed))
        {
            return [];
        }

        var cursor = ColumnsNavigation.CursorOfLane(tab, region, columns, width);
        var window = BoardWindows.For(columns.Count, cursor.Column, width);
        var compact = region.Compact;
        var content = region.BoardTop + BoardCards.TopRows;
        var found = new List<FlashLabel>();

        for (var position = 0; position < window.Count; position++)
        {
            var column = window.First + position;
            var cell = window.CellWidth(position);
            var group = columns[column];

            var shown = new BoardRowRange(screen.From - content, screen.To - content);
            var placed = CardsInView(tab, region, group, column, cursor.Scrolls[column], cell, shown);

            // The letter goes on the key row (the whole card when it is one line), which must be on screen.
            foreach (var card in placed.Where(card => screen.Contains(content + card.KeyRow)).Select(card => card.Card))
            {
                var fields = FieldsOf(group, card, cell, compact);

                foreach (var field in fields)
                {
                    FlashLabeler.BlockContinuations(field, text, blocked);
                }

                if (fields.Any(field => field.Contains(text, StringComparison.OrdinalIgnoreCase)))
                {
                    found.Add(LabelOf(group, column, card, compact) with { Lane = region.Key });
                }
                else if (FoldedMatch(group, card, text, blocked) is { } hidden)
                {
                    found.Add(LabelOf(group, column, card, compact) with { Lane = region.Key, Reveal = hidden });
                }
            }
        }

        found.Sort((left, right) => Compare(left, right, cursor));

        return found;
    }

    // The key of the first folded sub-task of the card whose key or summary holds the text.
    private static string? FoldedMatch(BoardColumnGroup group, int card, string text, HashSet<char> blocked)
    {
        if (!group.Folds.TryGetValue(group.Rows[card].Key, out var fold) || fold.Open)
        {
            return null;
        }

        string? found = null;

        foreach (var subtask in fold.Subtasks)
        {
            FlashLabeler.BlockContinuations(subtask.Key, text, blocked);
            FlashLabeler.BlockContinuations(subtask.Summary, text, blocked);

            if (subtask.Key.Contains(text, StringComparison.OrdinalIgnoreCase)
                || subtask.Summary.Contains(text, StringComparison.OrdinalIgnoreCase))
            {
                found ??= subtask.Key;
            }
        }

        return found;
    }

    private static IEnumerable<LabelSpot> CardsInView(
        TabState tab,
        LaneRegion region,
        BoardColumnGroup group,
        int column,
        int first,
        int cell,
        BoardRowRange shown)
    {
        var area = region.Area;

        if (area.Compact)
        {
            var count = Math.Max(0, Math.Min(group.Rows.Count, first + area.CardRows) - first);

            return Enumerable.Range(0, count).Select(row => new LabelSpot(first + row, row));
        }

        if (!region.HasHeader)
        {
            return BoardColumnLayout.Place(group, first, cell, area.CardRows).Select(SpotOf);
        }

        // A stacked lane is as tall as its cards: only those that reach the screen are laid out.
        var tops = ColumnsNavigation.CardTops(tab, region.Key, column, cell);

        return BoardColumnLayout.Slice(group, cell, tops, Math.Max(0, shown.From), shown.To).Select(SpotOf);
    }

    // The key row is the last but one: the bottom border or divider closes the card.
    private static LabelSpot SpotOf(PlacedCard placed)
    {
        return new LabelSpot(placed.Card, placed.Top + placed.Rows.Count - 2);
    }

    private static FlashLabel LabelOf(BoardColumnGroup group, int column, int card, bool compact)
    {
        var offset = compact ? 0 : FullCardLabelColumn + (group.IsNested(card) ? ChildIndent : 0);

        return new FlashLabel(card, 0, 0, offset, FlashLabeler.Eligible) { Column = column, Key = group.Rows[card].Key };
    }

    /// <summary>The texts of a card as drawn, a match must lie in one of them.</summary>
    private static List<string> FieldsOf(BoardColumnGroup group, int card, int cell, bool compact)
    {
        var issue = group.Rows[card];
        var nested = group.IsNested(card);

        if (compact)
        {
            var width = cell - RowMenuRoom.InCard(cell);
            var fold = group.Folds.GetValueOrDefault(issue.Key);
            var line = CardText.Compact(issue, false, nested, group.IsNested(card + 1), width, fold);

            return line.Length > 1 ? [line[1..]] : [];
        }

        var box = cell - (2 * Margin);

        if (box < MinimumBoxWidth)
        {
            return [];
        }

        var room = box - Borders - (nested ? ChildIndent : 0);
        var key = DisplayWidth.Fit(issue.Key, room - KeyLineReserve);

        var lines = CardText.CardSummary(issue.Summary, room - Padding);

        return lines.Second.Length > 0 ? [key, lines.First, lines.Second] : [key, lines.First];
    }

    private static int Compare(FlashLabel left, FlashLabel right, BoardCursor cursor)
    {
        var byColumn = Math.Abs(left.Column - cursor.Column).CompareTo(Math.Abs(right.Column - cursor.Column));

        if (byColumn != 0)
        {
            return byColumn;
        }

        var selected = cursor.Cards[left.Column];
        var byCard = Math.Abs(left.Row - selected).CompareTo(Math.Abs(right.Row - cursor.Cards[right.Column]));

        if (byCard != 0)
        {
            return byCard;
        }

        var byPosition = left.Column.CompareTo(right.Column);

        return byPosition != 0 ? byPosition : left.Row.CompareTo(right.Row);
    }

    private readonly record struct LabelSpot(int Card, int KeyRow);

    private readonly record struct BoardRowRange(int From, int To)
    {
        public bool Contains(int row)
        {
            return row >= From && row < To;
        }
    }
}
