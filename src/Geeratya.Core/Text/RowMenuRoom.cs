namespace Geeratya.Core.Text;

/// <summary>
/// The cells at the right end of a row that every list layout keeps free for the row menu marker <c>...</c> of the
/// focused row (<c>docs/internal/ux-mouse.md</c>, <c>RowMenuButton</c>). They are kept on every row, focused or not,
/// so no column moves with the cursor and the marker never covers text.
/// </summary>
public static class RowMenuRoom
{
    /// <summary>The marker text; three plain cells.</summary>
    public const string Marker = "...";

    /// <summary>The marker and the blank cell in front of it.</summary>
    public const int Cells = 4;

    /// <summary>A list, backlog or Details row narrower than this keeps no room and shows no marker.</summary>
    public const int MinRowWidth = 24;

    /// <summary>The same for a board card (the cells inside its side borders, or the line of a compact card).</summary>
    public const int MinCardWidth = 14;

    /// <summary>The cells kept in a list, backlog or Details row of <paramref name="width"/> cells.</summary>
    public static int InRow(int width)
    {
        return width >= MinRowWidth ? Cells : 0;
    }

    /// <summary>The cells kept in the line of a compact card of <paramref name="width"/> cells.</summary>
    public static int InCard(int width)
    {
        return width >= MinCardWidth ? Cells : 0;
    }
}
