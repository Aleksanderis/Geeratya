using Geeratya.Core.Boards;
using Geeratya.Core.Lists;
using Geeratya.Core.Text;
using Geeratya.Jira.Search.Models;

namespace Geeratya.Tui.Rendering;

public sealed partial class ColumnsBodyRenderer
{
    /// <summary>The cells between two borders: the column whose pane holds the run starting at <paramref name="start"/>.</summary>
    private static List<StyledSpan> Cell(
        BoardDrawing drawing,
        BoardCursor cursor,
        List<PaneRect> panes,
        int start,
        int length,
        int row,
        HashSet<string> marks,
        FlashCards? flash)
    {
        var position = 0;

        while (position + 1 < panes.Count && panes[position + 1].Column < start)
        {
            position++;
        }

        var column = drawing.Window.First + position;
        var spans = new List<StyledSpan>();

        AddCell(
            spans,
            drawing.Columns[column],
            cursor,
            column,
            drawing.Placements[position],
            row,
            drawing.Compact,
            length,
            marks,
            flash);

        return spans;
    }

    private static void AddCell(
        List<StyledSpan> spans,
        BoardColumnGroup group,
        BoardCursor cursor,
        int column,
        IReadOnlyList<PlacedCard> placed,
        int row,
        bool compact,
        int inner,
        HashSet<string> marks,
        FlashCards? flash)
    {
        if (group.Rows.Count == 0)
        {
            spans.Add(row == 0
                ? new StyledSpan(TextWidth.Pad($" {NoCardsText}", inner), TextRole.Muted)
                : new StyledSpan(new string(' ', inner), TextRole.Body));

            return;
        }

        var found = compact ? null : BoardColumnLayout.At(placed, row);
        var card = compact ? cursor.Scrolls[column] + row : found?.Card ?? group.Rows.Count;

        if (card >= group.Rows.Count)
        {
            spans.Add(new StyledSpan(new string(' ', inner), TextRole.Body));

            return;
        }

        var selected = column == cursor.Column && card == cursor.Cards[column];
        var issue = group.Rows[card];
        var marked = marks.Contains(issue.Key);
        var fold = group.Folds.GetValueOrDefault(issue.Key);

        if (compact)
        {
            var start = spans.Count;

            AddCompact(spans, issue, group, card, selected, marked, inner);
            DrawFlash(spans, start, flash, issue, true, false);

            return;
        }

        var part = found!.Part;
        var line = found.Rows[row - found.Top];
        var nextSelected = column == cursor.Column && card + 1 == cursor.Cards[column] && group.IsNested(card + 1);
        var first = spans.Count;

        var state = new CardState(selected, nextSelected, marked, fold?.Open, IsOneSummaryRow(found));

        AddBoxRow(spans, issue, line, part, state, inner);

        if (selected)
        {
            Tint(spans, first);
        }

        DrawFlash(spans, first, flash, issue, line.Kind == CardRowKind.Key, true);
    }

    /// <summary>
    /// Draws the flash jump on a card row: the match strong and, on the key row (or the one line of a compact card),
    /// the letter over the cell before the key. A card without a label is left alone.
    /// </summary>
    private static void DrawFlash(
        List<StyledSpan> spans,
        int first,
        FlashCards? flash,
        IssueSummary issue,
        bool letterRow,
        bool full)
    {
        if (flash is null || !flash.Labels.TryGetValue(issue.Key, out var label))
        {
            return;
        }

        var line = new StyledLine(spans.GetRange(first, spans.Count - first));
        var plain = line.PlainText;
        var from = label.LabelColumn + 1;
        var start = full && letterRow
            ? MatchInKey(plain, issue.Key, flash.Text, from)
            : plain.IndexOf(flash.Text, from, StringComparison.OrdinalIgnoreCase);
        var width = start < 0 ? 0 : DisplayWidth.Of(plain.Substring(start, flash.Text.Length));
        var column = start < 0 ? 0 : DisplayWidth.Of(plain[..start]);
        var drawn = label with
        {
            MatchColumn = column,
            MatchWidth = width,
            LabelColumn = letterRow ? label.LabelColumn : -1,
        };

        spans.RemoveRange(first, spans.Count - first);
        spans.AddRange(FlashOverlay.Apply(line, drawn).Spans);
    }

    /// <summary>Where the typed text sits inside the key on the key row, -1 when it is not part of the key.</summary>
    private static int MatchInKey(string plain, string key, string text, int from)
    {
        var keyAt = plain.IndexOf(key, from, StringComparison.Ordinal);
        var inKey = keyAt < 0 ? -1 : key.IndexOf(text, StringComparison.OrdinalIgnoreCase);

        return inKey < 0 ? -1 : keyAt + inKey;
    }

    /// <summary>
    /// One-line card: only the cursor card is tinted, and it keeps the issue-type colour of its marker; a card the
    /// cursor would land on in another column is drawn like any other (no mark).
    /// </summary>
    private static void AddCompact(
        List<StyledSpan> spans,
        IssueSummary issue,
        BoardColumnGroup group,
        int card,
        bool selected,
        bool marked,
        int inner)
    {
        var nested = group.IsNested(card);
        var more = group.IsNested(card + 1);
        var fold = group.Folds.GetValueOrDefault(issue.Key);
        var width = inner - RowMenuRoom.InCard(inner);
        var line = TextWidth.Pad(CardText.Compact(issue, marked, nested, more, width, fold), inner);
        var at = nested ? 2 : 1;
        var ground = selected ? SpanGround.Selection : SpanGround.Page;

        if (line.Length < at + 1)
        {
            spans.Add(new StyledSpan(line, TextRole.Body, ground));

            return;
        }

        spans.Add(new StyledSpan(line[..1], TextRole.Body, ground));

        if (at > 1)
        {
            spans.Add(new StyledSpan(line[1..at], TextRole.Body, ground));
        }

        spans.Add(new StyledSpan(line.Substring(at, 1), IssueTypeRole.For(issue.IssueType), ground));
        spans.Add(new StyledSpan(line[(at + 1)..], TextRole.Body, ground));
    }

    /// <summary>
    /// The selected card: its text and type colour sit on the selection tint (<see cref="SpanGround.Selection"/>), so
    /// the type colour survives; the frame keeps the focus accent and the margins stay on the page.
    /// </summary>
    private static void Tint(List<StyledSpan> spans, int first)
    {
        for (var index = first + 1; index < spans.Count - 1; index++)
        {
            var span = spans[index];

            if (span.Role == TextRole.Selected)
            {
                spans[index] = span with { Role = TextRole.Body, Ground = SpanGround.Selection };
            }
            else if (IsQuietable(span.Role))
            {
                spans[index] = span with { Ground = SpanGround.Selection };
            }
        }
    }

    private static bool IsQuietable(TextRole role)
    {
        return role is TextRole.Body or TextRole.Muted or TextRole.Strong or TextRole.Key or TextRole.IssueKey or TextRole.PriorityHigh
            or TextRole.UnassignedChip
            or TextRole.PriorityMedium or TextRole.PriorityLow
            or TextRole.TypeEpic or TextRole.TypeStory or TextRole.TypeBug or TextRole.TypeTask or TextRole.TypeSubtask
            or TextRole.StatusToDo
            or TextRole.StatusInProgress or TextRole.StatusDone;
    }

    private static bool IsOneSummaryRow(PlacedCard card)
    {
        return card.Rows.Count(static row => row.Kind == CardRowKind.Summary) == 1;
    }
}
