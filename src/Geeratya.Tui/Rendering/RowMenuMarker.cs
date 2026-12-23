using System.Text;
using Geeratya.Core.Keymap;
using Geeratya.Core.Mouse;
using Geeratya.Core.State;
using Geeratya.Core.Views;
using Geeratya.Core.Text;

namespace Geeratya.Tui.Rendering;

/// <summary>
/// The <c>...</c> marker at the right end of the focused row: the selected list row and backlog row, the first summary
/// row of the selected board card and the cursor line of an opened issue (<c>docs/internal/ux-mouse.md</c>,
/// <c>RowMenuButton</c>). It is text, so it shows in every colour tier and in ASCII. A click on it opens the actions
/// menu without moving the cursor, a second mouse path to <c>&lt;space&gt;a</c> for terminals whose multiplexer
/// swallows the right-click. The cells it covers are reported back so the hit test uses what was drawn. Every layout
/// keeps those cells blank on every row (<see cref="RowMenuRoom"/>), so it is always the last thing on the row and
/// never covers text; a row or card too narrow to keep them shows none (right-click and <c>&lt;space&gt;a</c> still
/// open the menu).
/// </summary>
public static class RowMenuMarker
{
    /// <summary>
    /// Replaces the last cells of the focused row of <paramref name="body"/> with the marker and returns its cells
    /// (body rows), or null when no marker is drawn: not in Normal mode, an overlay or special screen covers the body,
    /// the cursor is not on an issue (a sprint header), or the row is too narrow. <paramref name="limit"/> is where
    /// the content of the cursor's pane of an opened issue ends (null in a view, whose selected cells say it), so the
    /// marker never lands in another pane of the same line or in the view around the popup.
    /// </summary>
    public static OverlayRegion? Stamp(List<StyledLine> body, AppState state, int? limit = null)
    {
        if (!Applies(state, out var key))
        {
            return null;
        }

        var row = FocusedRow(body, key);

        if (row < 0 || Selected(body[row]) is not { } run)
        {
            return null;
        }

        var end = limit ?? run.End;
        var start = end - RowMenuRoom.Marker.Length;
        var minimum = key is not null && IsColumns(state) ? RowMenuRoom.MinCardWidth : RowMenuRoom.MinRowWidth;

        if (end - run.Start < minimum || !IsBlank(body[row], start, end))
        {
            return null;
        }

        body[row] = Replace(body[row], start, end);

        return new OverlayRegion(MouseTarget.RowMenuButton, row, start, RowMenuRoom.Marker.Length, 1, 0);
    }

    // key stays null for an opened issue (the cursor line has no key to look for).
    private static bool Applies(AppState state, out string? key)
    {
        key = null;

        if (state.Mode != InputMode.Normal || state.Picker is not null || state.Jump is not null
            || state.Editor is not null || state.ProfileList is not null || state.SettingsScreen is not null
            || state.ContextMenu is not null || state.Form is not null)
        {
            return false;
        }

        if (state.Session.Active is not { } id
            || state.Session.Tabs.FirstOrDefault(candidate => candidate.Id == id) is not { } tab)
        {
            return false;
        }

        if (tab.Detail.Count > 0)
        {
            return true;
        }

        if (tab.Selected < 0 || tab.Selected >= tab.Rows.Count || tab.FocusedSprintId is not null)
        {
            return false;
        }

        // A board draws the card of its column cursor, which the list index and SelectedKey do not have to name (a
        // board just opened).
        key = tab.Definition.Layout == ViewLayout.Columns
            ? ColumnsNavigation.SelectedIssue(tab)?.Key
            : tab.Rows[tab.Selected].Key;

                return true;
    }

    private static bool IsColumns(AppState state)
    {
        var tab = state.Session.Tabs.First(candidate => candidate.Id == state.Session.Active);

        return tab.Definition.Layout == ViewLayout.Columns;
    }

    // The first row of the selected cells that show the key (an opened issue: the first selected row). A board card
    // shows its key on its last text row, so the search then walks up to the first row of the card.
    private static int FocusedRow(List<StyledLine> body, string? key)
    {
        for (var row = 0; row < body.Count; row++)
        {
            if (Selected(body[row]) is not { } run || (key is not null && !HasKey(body[row], key)))
            {
                continue;
            }

            while (key is not null && row > 0 && Selected(body[row - 1]) is { } above && above.Start == run.Start)
            {
                row--;
            }

            return row;
        }

        return -1;
    }

    private static bool HasKey(StyledLine line, string key)
    {
        var text = line.PlainText;
        var at = text.IndexOf(key, StringComparison.Ordinal);

        while (at >= 0)
        {
            var end = at + key.Length;

            if (end == text.Length || !char.IsLetterOrDigit(text[end]))
            {
                return true;
            }

            at = text.IndexOf(key, end, StringComparison.Ordinal);
        }

        return false;
    }

    // The cells from the first to the last selected-styled span of a line, null when it has none.
    private static Cells? Selected(StyledLine line)
    {
        var column = 0;
        int? start = null;
        var end = 0;

        foreach (var span in line.Spans)
        {
            var width = TextWidth.Of(span.Text);

            if (IsSelected(span))
            {
                start ??= column;
                end = column + width;
            }

            column += width;
        }

        return start is { } from ? new Cells(from, end) : null;
    }

    private static bool IsBlank(StyledLine line, int from, int to)
    {
        var column = 0;

        foreach (var span in line.Spans)
        {
            foreach (var rune in span.Text.EnumerateRunes())
            {
                var width = TextWidth.Of(rune);

                if (column + width > from && column < to && rune.Value != ' ')
                {
                    return false;
                }

                column += width;
            }
        }

        return column >= to;
    }

    private static bool IsSelected(StyledSpan span)
    {
        // The view behind the popup keeps its selected row, dimmed: it is not the cursor.
        if (span.Ground.HasFlag(SpanGround.Dim))
        {
            return false;
        }

        // A focused field block of the Details pane: its bar and the chips on its focused fill are selected too.
        return span.Role is TextRole.Selected or TextRole.SelectionBar
            || (span.Ground & (SpanGround.Selection | SpanGround.Cursor | SpanGround.ValueFocus)) != 0;
    }

    // The line with the cells [start, end) drawn as the marker, in the style of the span that holds the first of them;
    // a wide glyph cut by the edge becomes spaces.
    private static StyledLine Replace(StyledLine line, int start, int end)
    {
        var spans = new List<StyledSpan>(line.Spans.Count);
        var column = 0;
        var placed = false;

        foreach (var span in line.Spans)
        {
            var text = new StringBuilder();

            foreach (var rune in span.Text.EnumerateRunes())
            {
                var from = column;
                var to = column + TextWidth.Of(rune);

                column = to;

                if (to <= start || from >= end)
                {
                    text.Append(rune.ToString());
                    continue;
                }

                if (from < start)
                {
                    text.Append(' ', start - from);
                }

                if (!placed)
                {
                    text.Append(RowMenuRoom.Marker);
                    placed = true;
                }

                if (to > end)
                {
                    text.Append(' ', to - end);
                }
            }

            spans.Add(span with { Text = text.ToString() });
        }

        return new StyledLine(spans);
    }

    private readonly record struct Cells(int Start, int End);
}
