using Geeratya.Jira.Search.Models;

namespace Geeratya.Core.Boards;

/// <summary>The sub-tasks a card of a column folds and unfolds (<c>z a</c>).</summary>
/// <param name="Open">The card is expanded, so they show under it.</param>
/// <param name="Subtasks">
/// The sub-tasks under the card, shown or not: the cards of the column grouped under it and the rows listed from its
/// stubs for those that are no card of the source.
/// </param>
public sealed record ColumnFold(bool Open, IReadOnlyList<IssueSummary> Subtasks);
