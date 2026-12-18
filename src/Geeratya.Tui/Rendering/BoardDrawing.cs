using Geeratya.Core.Boards;

namespace Geeratya.Tui.Rendering;

/// <summary>What the rows of one framed board are composed from.</summary>
/// <param name="Columns">The columns as shown.</param>
/// <param name="Cursor">The lane's cursor.</param>
/// <param name="Window">The columns drawn.</param>
/// <param name="Placements">The cards laid out in each drawn column; empty lists for one-line cards.</param>
/// <param name="Width">The body width.</param>
/// <param name="CardRows">The rows between the edges of the frame.</param>
/// <param name="Compact">Cards are drawn on one line.</param>
/// <param name="Focused">The cursor is in this board.</param>
public sealed record BoardDrawing(
    IReadOnlyList<BoardColumnGroup> Columns,
    BoardCursor Cursor,
    BoardWindow Window,
    IReadOnlyList<IReadOnlyList<PlacedCard>> Placements,
    int Width,
    int CardRows,
    bool Compact,
    bool Focused);
