using Geeratya.Jira.Search.Models;

namespace Geeratya.Core.Boards;

/// <summary>The issues of one board column, in display order.</summary>
/// <param name="Name">The column name from the board configuration.</param>
/// <param name="Rows">
/// The rows the column shows: in the order they were loaded, except that a child follows its parent when the parent
/// is in the same column (see <c>BoardColumns.Arrange</c>). Folded sub-tasks are not among them.
/// </param>
/// <param name="Nested">
/// Per row, whether it is shown under its parent (the parent is an earlier row of this column). Empty means none.
/// </param>
public sealed record BoardColumnGroup(string Name, IReadOnlyList<IssueSummary> Rows, IReadOnlyList<bool>? Nested = null)
{
    private static readonly IReadOnlyDictionary<string, ColumnFold> _noFolds = new Dictionary<string, ColumnFold>();

    /// <summary>The cards that have sub-tasks to fold, by key. A card without an entry shows no fold mark.</summary>
    public IReadOnlyDictionary<string, ColumnFold> Folds { get; init; } = _noFolds;

    /// <summary>The issues of the column that are folded away, which the column count still includes.</summary>
    public int FoldedCards { get; init; }

    /// <summary>Whether row <paramref name="index"/> sits under its parent card in this column.</summary>
    public bool IsNested(int index)
    {
        return Nested is not null && index >= 0 && index < Nested.Count && Nested[index];
    }
}
