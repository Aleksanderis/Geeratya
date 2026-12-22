namespace Geeratya.Core.Detail;

/// <summary>
/// Where the wide overlay of the issue detail and the create form sits in the body (<c>docs/internal/ux-screens.md</c>, "Where
/// it is drawn"): a card that takes the space there is, two columns of the view left at each side and one row above
/// and below (the backdrop that closes it on a click); the panes sit inside the card's frame and padding. Below 100
/// columns it fills the body, with no card, no margin and no backdrop. Pure.
/// </summary>
/// <param name="Left">The first column of the panes (inside the card).</param>
/// <param name="Top">The first body row of the panes.</param>
/// <param name="Width">The width of the panes in columns.</param>
/// <param name="Height">The height of the panes in rows.</param>
/// <param name="Fills">The overlay fills the whole body, so nothing of the view shows behind it.</param>
public sealed record DetailOverlayGeometry(int Left, int Top, int Width, int Height, bool Fills)
{
    /// <summary>Terminal widths below this fill the body.</summary>
    public const int FillBelow = 100;

    /// <summary>Columns between the card's edge and the panes: the frame and one column of padding.</summary>
    public const int CardInsetColumns = 2;

    /// <summary>Rows between the card's edge and the panes: the frame.</summary>
    public const int CardInsetRows = 1;

    private const int MarginColumns = 4;
    private const int MarginRows = 2;

    /// <summary>The first column of the card (its frame); the panes start <see cref="CardInsetColumns"/> later.</summary>
    public int CardLeft => Fills ? Left : Left - CardInsetColumns;

    /// <summary>The first body row of the card (its frame).</summary>
    public int CardTop => Fills ? Top : Top - CardInsetRows;

    /// <summary>The width of the card, frame and padding included.</summary>
    public int CardWidth => Fills ? Width : Width + (2 * CardInsetColumns);

    /// <summary>The height of the card, frame included.</summary>
    public int CardHeight => Fills ? Height : Height + (2 * CardInsetRows);

    /// <summary>The overlay for <paramref name="width"/> terminal columns and <paramref name="bodyHeight"/> body rows.</summary>
    public static DetailOverlayGeometry Place(int width, int bodyHeight)
    {
        if (width < FillBelow || bodyHeight <= MarginRows)
        {
            return new DetailOverlayGeometry(0, 0, Math.Max(0, width), Math.Max(0, bodyHeight), true);
        }

        const int left = MarginColumns / 2;
        const int top = MarginRows / 2;

        return new DetailOverlayGeometry(
            left + CardInsetColumns,
            top + CardInsetRows,
            width - MarginColumns - (2 * CardInsetColumns),
            Math.Max(0, bodyHeight - MarginRows - (2 * CardInsetRows)),
            false);
    }

    /// <summary>Whether body cell (<paramref name="column"/>, <paramref name="row"/>) is inside the card.</summary>
    public bool Contains(int column, int row)
    {
        return column >= CardLeft && column < CardLeft + CardWidth && row >= CardTop && row < CardTop + CardHeight;
    }
}
