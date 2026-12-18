using Geeratya.Core.Lists;

namespace Geeratya.Core.Boards;

/// <summary>
/// The card area of a drawn board: the rows between the top and the bottom edge, and whether cards are one line. A
/// stacked lane is as tall as its cards but takes <paramref name="Compact"/> from the screen (#1138).
/// </summary>
/// <param name="CardRows">The rows between the edges.</param>
/// <param name="Compact">Cards are drawn on one line.</param>
public readonly record struct BoardArea(int CardRows, bool Compact)
{
    /// <summary>The area of a board of <paramref name="visibleRows"/> list rows.</summary>
    public static BoardArea Of(int visibleRows)
    {
        return new BoardArea(
            BoardCards.CardRows(visibleRows, ListLayout.HeaderRows),
            BoardCards.IsCompact(visibleRows, ListLayout.HeaderRows));
    }
}
