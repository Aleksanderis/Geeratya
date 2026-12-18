using Geeratya.Core.Lists;

namespace Geeratya.Core.Boards;

/// <summary>
/// The room a board in the columns layout has: the rows of its card area and the width of the body. The cell width of
/// a column (and with it the height of every card) follows from the width, so scrolloff and paging count real cards.
/// A width of 0 (the host has not reported one yet) measures every full card at its tallest.
/// </summary>
/// <param name="VisibleRows">The list's visible rows (<see cref="Views.TabState.VisibleRows"/>).</param>
/// <param name="Width">The body width in cells, 0 while unknown.</param>
/// <param name="Unscrolled">
/// The columns are drawn whole (stacked lanes, #1138, which scroll as one), so no column scrolls on its own.
/// </param>
/// <param name="NoContext">A column scrolls only to show the selected card (a pointer placed it).</param>
public readonly record struct BoardViewport(int VisibleRows, int Width, bool Unscrolled = false, bool NoContext = false)
{
    /// <summary>The rows between the top and the bottom edge of the frame.</summary>
    public int CardRows => BoardCards.CardRows(VisibleRows, ListLayout.HeaderRows);

    /// <summary>Whether cards are drawn on one line.</summary>
    public bool Compact => BoardCards.IsCompact(VisibleRows, ListLayout.HeaderRows);
}
