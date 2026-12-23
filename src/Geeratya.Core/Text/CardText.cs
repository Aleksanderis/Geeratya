using Geeratya.Core.Boards;
using Geeratya.Core.Lists;
using Geeratya.Jira.Search.Models;

namespace Geeratya.Core.Text;

/// <summary>
/// Text of a board card: the summary wrapped over two lines. Pure; widths go through <see cref="DisplayWidth"/>.
/// </summary>
public static class CardText
{
    private const string Ellipsis = "…";
    private const string ParentMark = "↑";
    private const string MarkedMark = "*";
    private const string Blank = " ";

    /// <summary>
    /// The one-line form of a card in the columns layout: blank first cell (a flash label can take it), tree branch, type marker, set mark, key, parent
    /// and summary, cut to <paramref name="width"/>. The cursor card is shown by the selection tint, not a mark.
    /// </summary>
    public static string Compact(
        IssueSummary issue,
        bool marked,
        bool nested,
        bool more,
        int width,
        ColumnFold? fold = null)
    {
        var marker = IssueTypeMarker.For(issue.IssueType);
        var branch = nested ? (more ? "├" : "└") : string.Empty;
        var parent = !nested && issue.Parent is { } owner ? $" {ParentMark}{owner.Key}" : string.Empty;
        var star = marked ? MarkedMark : Blank;

        return Shorten($"{Blank}{branch}{marker}{star}{issue.Key}{FoldMarkOf(fold)}{parent} {issue.Summary}", width);
    }

    /// <summary>The fold mark of a card with sub-tasks, empty without them.</summary>
    public static string FoldMarkOf(ColumnFold? fold)
    {
        if (fold is null)
        {
            return string.Empty;
        }

        return fold.Open ? " ▾" : " ▸";
    }

    /// <summary>
    /// The summary over two lines of at most <paramref name="width"/> columns. The first line breaks at the last
    /// space that fits (a word longer than the line is cut); the second ends with an ellipsis when it does not fit.
    /// </summary>
    public static CardLines TwoLines(string summary, int width)
    {
        return TwoLines(summary, width, width);
    }

    /// <summary>
    /// The summary of a full card whose text rows are <paramref name="width"/> cells: the first line ends before the
    /// row menu marker (<see cref="RowMenuRoom"/>; the marker may use the padding cell after the text).
    /// </summary>
    public static CardLines CardSummary(string summary, int width)
    {
        return TwoLines(summary, CardFirstWidth(width), width);
    }

    /// <summary>
    /// The cells of the first summary line of a card whose text rows are <paramref name="width"/> cells.
    /// </summary>
    public static int CardFirstWidth(int width)
    {
        // The row inside the side borders is the text and a padding cell each side.
        return width + 2 >= RowMenuRoom.MinCardWidth ? width - (RowMenuRoom.Cells - 1) : width;
    }

    private static CardLines TwoLines(string summary, int firstWidth, int width)
    {
        var text = summary.Trim();

        if (width <= 0 || text.Length == 0)
        {
            return new CardLines(string.Empty, string.Empty);
        }

        var fitted = DisplayWidth.Fit(text, firstWidth);

        if (fitted.Length == text.Length)
        {
            return new CardLines(text, string.Empty);
        }

        var space = fitted.LastIndexOf(' ');
        var cut = space > 0 ? space : fitted.Length;
        var rest = text[cut..].TrimStart();

        return new CardLines(text[..cut].TrimEnd(), Shorten(rest, width));
    }

    /// <summary>
    /// <paramref name="text"/> cut to <paramref name="width"/> columns, ending with an ellipsis when it was cut.
    /// </summary>
    public static string Shorten(string text, int width)
    {
        if (DisplayWidth.Of(text) <= width)
        {
            return text;
        }

        if (width <= 1)
        {
            return DisplayWidth.Fit(text, width);
        }

        return $"{DisplayWidth.Fit(text, width - 1)}{Ellipsis}";
    }
}
