namespace Geeratya.Core.Detail;

/// <summary>
/// Where the wide overlay of the issue detail and the create form sits in the body (<c>docs/internal/ux-screens.md</c>, "Where
/// it is drawn"): a centred card at most <see cref="DefaultCardWidth"/> columns wide, at least two columns of the view
/// left at each side and one row above and below (the backdrop that closes it on a click); in full screen the card
/// has no width cap. The panes sit inside the card's frame and padding. Below 100 columns it fills the body, with no
/// card, no margin and no backdrop. Pure.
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

    /// <summary>The widest card outside full screen, so a description stays readable on a wide terminal.</summary>
    public const int DefaultCardWidth = 176;

    /// <summary>Columns between the card's edge and the panes: the frame and one column of padding.</summary>
    public const int CardInsetColumns = 2;

    /// <summary>Rows between the card's edge and the panes: the frame.</summary>
    public const int CardInsetRows = 1;

    private const int MarginColumns = 4;
    private const int MarginRows = 2;

    /// <summary>Whether the cap makes the card narrower than full screen at <paramref name="width"/> columns.</summary>
    public static bool IsCapped(int width)
    {
        return width - MarginColumns > DefaultCardWidth;
    }

    /// <summary>The first column of the card (its frame); the panes start <see cref="CardInsetColumns"/> later.</summary>
    public int CardLeft => Fills ? Left : Left - CardInsetColumns;

    /// <summary>The first body row of the card (its frame).</summary>
    public int CardTop => Fills ? Top : Top - CardInsetRows;

    /// <summary>The width of the card, frame and padding included.</summary>
    public int CardWidth => Fills ? Width : Width + (2 * CardInsetColumns);

    /// <summary>The height of the card, frame included.</summary>
    public int CardHeight => Fills ? Height : Height + (2 * CardInsetRows);

    /// <summary>The overlay for <paramref name="width"/> terminal columns and <paramref name="bodyHeight"/> body rows.</summary>
    /// <param name="width">Terminal width in columns.</param>
    /// <param name="bodyHeight">Body rows.</param>
    /// <param name="fullScreen">The card takes the width of the terminal, past <see cref="DefaultCardWidth"/>.</param>
    public static DetailOverlayGeometry Place(int width, int bodyHeight, bool fullScreen)
    {
        if (width < FillBelow || bodyHeight <= MarginRows)
        {
            return new DetailOverlayGeometry(0, 0, Math.Max(0, width), Math.Max(0, bodyHeight), true);
        }

        const int top = MarginRows / 2;
        var widest = fullScreen ? width : DefaultCardWidth;
        var cardWidth = Math.Min(width - MarginColumns, widest);
        var left = (width - cardWidth) / 2;

        return new DetailOverlayGeometry(
            left + CardInsetColumns,
            top + CardInsetRows,
            cardWidth - (2 * CardInsetColumns),
            Math.Max(0, bodyHeight - MarginRows - (2 * CardInsetRows)),
            false);
    }

    /// <summary>Whether body cell (<paramref name="column"/>, <paramref name="row"/>) is inside the card.</summary>
    public bool Contains(int column, int row)
    {
        return column >= CardLeft && column < CardLeft + CardWidth && row >= CardTop && row < CardTop + CardHeight;
    }
}
