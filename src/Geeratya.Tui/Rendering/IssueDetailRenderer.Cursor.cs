using Geeratya.Core.Detail;
using Geeratya.Core.Text;

namespace Geeratya.Tui.Rendering;

// How the cursor row, the focused block and the Visual range are drawn.
public sealed partial class IssueDetailRenderer
{
    /// <summary>
    /// A line of the Visual selection (<c>v</c>) in the range tint between the borders; the cursor line, the moving
    /// end, keeps the selected tint.
    /// </summary>
    private static StyledLine InRange(StyledLine drawn, int index, LineBlock? range, int cursor)
    {
        if (range is null || index < range.Start || index >= range.End || index == cursor)
        {
            return drawn;
        }

        var spans = drawn.Spans.Select(static span => IsBorderSpan(span)
            ? span
            : Tinted(span, TextRole.Range, SpanGround.Range));

        return new StyledLine(spans.ToArray());
    }

    /// <summary>
    /// Shows the cursor row: everything between the borders in the selected role. There is no <c>&gt;</c> mark in any
    /// pane, so every pane marks its cursor the same way (the filled sidebar fields use their own bar).
    /// </summary>
    private static StyledLine CursorLine(StyledLine line)
    {
        return new StyledLine(line.Spans.Select(static span => IsBorderSpan(span) ? span : Selected(span)).ToArray());
    }

    private static StyledSpan Selected(StyledSpan span)
    {
        return Tinted(span, TextRole.Selected, SpanGround.Selection);
    }

    // A chip keeps its own fill and a coloured value its colour, as on the selected row of a list; plain text takes
    // the tint role.
    private static StyledSpan Tinted(StyledSpan span, TextRole role, SpanGround ground)
    {
        return span.Role switch
        {
            TextRole.LabelChip0 or TextRole.LabelChip1 or TextRole.LabelChip2 or TextRole.LabelChip3
                or TextRole.LabelChip4 => span,
            TextRole.IssueKey or TextRole.UnassignedChip or TextRole.StatusToDo or TextRole.StatusInProgress
                or TextRole.StatusDone or TextRole.TypeEpic or TextRole.TypeStory or TextRole.TypeBug
                or TextRole.TypeTask or TextRole.TypeSubtask or TextRole.PriorityHigh or TextRole.PriorityMedium
                or TextRole.PriorityLow => span with { Ground = span.Ground | ground },
            _ => span with { Role = role, Ground = span.Ground | ground },
        };
    }

    private static StyledLine RowLine(
        StyledLine drawn,
        int index,
        int cursor,
        LineBlock? block,
        DetailDocument document,
        bool ascii)
    {
        if (block is not null && index >= block.Start && index < block.End)
        {
            var filled = document.SectionIds[document.SectionAt(index)] == PaneIds.Details;

            if (filled)
            {
                return DetailsRow(drawn, index, block, ascii);
            }

            return FieldLine(drawn, index == block.Start, ascii);
        }

        return index == cursor ? CursorLine(Untinted(drawn)) : drawn;
    }

    // A row of the focused Details block: the label row stays, the value rows take the field focus. A block of one
    // row (the attachments row) has no value row, so it is marked like any other cursor row.
    private static StyledLine DetailsRow(StyledLine line, int index, LineBlock block, bool ascii)
    {
        if (block.End - block.Start == 1)
        {
            return CursorLine(line);
        }

        return index == block.Start ? line : FieldBlock.Focus(line, ascii);
    }

    /// <summary>A comment's header bar loses its tint under the cursor: the selection tint takes its place.</summary>
    private static StyledLine Untinted(StyledLine line)
    {
        if (!line.Spans.Any(static span => span.Role == TextRole.ValueBlock))
        {
            return line;
        }

        return new StyledLine([.. line.Spans.Select(Untinted)]);
    }

    private static StyledSpan Untinted(StyledSpan span)
    {
        return span.Role == TextRole.ValueBlock ? span with { Role = TextRole.Selected } : span;
    }

    /// <summary>
    /// A row of the focused field: the whole row between the borders in the selected role (label, value and padding),
    /// so
    /// a wrapped value reads as one bar; the first row also carries the <c>&gt;</c> mark, so focus is not colour alone.
    /// </summary>
    private static StyledLine FieldLine(StyledLine line, bool first, bool ascii)
    {
        var marked = first ? CursorLine(line) : line;
        var spans = marked.Spans.Select(span => IsBorderSpan(span) ? span : Focused(span, ascii));

        return new StyledLine(spans.ToArray());
    }

    private static StyledSpan Focused(StyledSpan span, bool ascii)
    {
        var text = ascii && span.Role == TextRole.Editable ? span.Text.Replace('▾', 'v') : span.Text;

        return Selected(span with { Text = text });
    }
}
