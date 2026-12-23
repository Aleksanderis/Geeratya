using Geeratya.Core.Text;
using Geeratya.Core.Keymap;
using Geeratya.Core.State;

namespace Geeratya.Tui.Rendering;

/// <summary>A screen cell the caret is before.</summary>
public readonly record struct CaretCell(int Column, int Row)
{
    /// <summary>True while text is typed: only then is a cursor shown.</summary>
    public static bool IsTyping(AppState state)
    {
        return state.Mode is InputMode.Insert or InputMode.Command
            || (state.Mode == InputMode.Help && state.HelpFiltering);
    }

    /// <summary>
    /// The marked cell of a frame (<see cref="StyledSpan.Caret"/>): the last one of the body that is not dimmed (the
    /// box on top), else the one of the status line, which is the row after the body.
    /// </summary>
    public static CaretCell? Find(IReadOnlyList<StyledLine> header, IReadOnlyList<StyledLine> body, StyledLine status)
    {
        for (var row = body.Count - 1; row >= 0; row--)
        {
            if (ColumnOf(body[row]) is { } column)
            {
                return new CaretCell(column, header.Count + row);
            }
        }

        return ColumnOf(status) is { } found ? new CaretCell(found, header.Count + body.Count) : null;
    }

    private static int? ColumnOf(StyledLine line)
    {
        var column = 0;

        foreach (var span in line.Spans)
        {
            if (span.Caret && !span.Ground.HasFlag(SpanGround.Dim))
            {
                return column;
            }

            column += TextWidth.Of(span.Text);
        }

        return null;
    }
}
