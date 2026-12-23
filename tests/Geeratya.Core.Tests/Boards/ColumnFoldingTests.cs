using Geeratya.Core.Boards;
using Geeratya.Core.Views;
using Geeratya.Jira.Boards.Models;
using Geeratya.Jira.Search.Models;

namespace Geeratya.Core.Tests.Boards;

[Trait("Os", "Independent")]
public class ColumnFoldingTests
{
    private static readonly IssueStatus _toDo = new("1", "To Do", "new");
    private static readonly IssueStatus _done = new("3", "Done", "done");

    [Fact]
    public void GivenAStoryUnderAnEpic_WhenArranging_ThenOnlyTheSubtasksFoldAndTheEpicChildStays()
    {
        var rows = EpicStoryAndSubtask();

        var column = BoardColumns.Arrange("To Do", rows);

        Assert.Equal(["E-1", "S-1"], column.Rows.Select(row => row.Key));
        Assert.True(column.IsNested(1));
        Assert.Equal(1, column.FoldedCards);
        Assert.False(column.Folds["S-1"].Open);
        Assert.False(column.Folds.ContainsKey("E-1"));
    }

    [Fact]
    public void GivenAStoryUnderAnEpic_WhenExpandingTheStory_ThenItsSubtaskFollowsIt()
    {
        var rows = EpicStoryAndSubtask();

        var column = BoardColumns.Arrange("To Do", rows, ["S-1"], new SourceKeys(rows));

        Assert.Equal(["E-1", "S-1", "T-1"], column.Rows.Select(row => row.Key));
        Assert.Equal(0, column.FoldedCards);
    }

    [Fact]
    public void GivenSubtasksSomeCardsAndSomeNot_WhenExpandingANestedStory_ThenBothShowOnceUnderIt()
    {
        var rows = EpicStoryAndSubtask();
        rows[1] = rows[1] with { Subtasks = [Stub("T-1", _toDo), Stub("T-9", _done)] };

        var column = BoardColumns.Arrange("To Do", rows, ["S-1"], new SourceKeys(rows));

        Assert.Equal(["E-1", "S-1", "T-1", "T-9"], column.Rows.Select(row => row.Key));
        Assert.All([1, 2, 3], index => Assert.True(column.IsNested(index)));
    }

    [Fact]
    public void GivenASubtaskInAnotherColumn_WhenArranging_ThenItKeepsItsCardAndTheParentShowsNoFold()
    {
        var parent = Row("S-1", "Story", null, _toDo) with { Subtasks = [Stub("T-1", _done)] };
        IssueSummary[] all = [parent, Row("T-1", "Sub-task", "S-1", _done)];

        var column = BoardColumns.Arrange("To Do", [parent], ["S-1"], new SourceKeys(all));

        Assert.Single(column.Rows);
        Assert.Empty(column.Folds);
    }

    [Fact]
    public void GivenAFoldedSubtask_WhenRevealing_ThenItsParentExpands()
    {
        var tab = Tab(EpicStoryAndSubtask());

        var revealed = SubtaskFolds.Reveal(tab, "T-1");

        Assert.Equal(["S-1"], revealed.ExpandedSubtasks);
        Assert.Equal("T-1", ColumnsNavigation.SelectedIssue(ColumnsNavigation.Select(tab, "T-1"))?.Key);
    }

    [Fact]
    public void GivenTheParentMovedIntoTheSelectedSubtasksColumn_WhenTheRowsAreReplaced_ThenItStaysSelected()
    {
        var rows = EpicStoryAndSubtask();
        var apart = Tab([rows[0], rows[1], rows[2] with { Status = _done }]);
        var before = ColumnsNavigation.Select(apart, "T-1");

        var together = new[] { rows[0], rows[1] with { Status = _done }, rows[2] with { Status = _done } };

        var after = SubtaskFolds.Keep(before, before with { Rows = together });

        Assert.Equal("T-1", ColumnsNavigation.SelectedIssue(after)?.Key);
    }

    [Fact]
    public void GivenFoldedSubtasks_WhenBuildingTheHeader_ThenTheCountStillIncludesThem()
    {
        var column = BoardColumns.Arrange("To Do", EpicStoryAndSubtask());

        Assert.Equal("To Do 3", BoardHeaderText.Title(column, false));
    }

    private static IssueSummary[] EpicStoryAndSubtask()
    {
        var story = Row("S-1", "Story", "E-1", _toDo) with { Subtasks = [Stub("T-1", _toDo)] };

        return [Row("E-1", "Epic", null, _toDo), story, Row("T-1", "Sub-task", "S-1", _toDo)];
    }

    private static TabState Tab(IssueSummary[] rows)
    {
        var board = new BoardConfiguration(
            4,
            "Board",
            BoardType.Kanban,
            [new BoardColumn("To Do", ["1"]), new BoardColumn("Done", ["3"])],
            "1",
            null,
            null,
            null);

        return TabState.Opened(
            new TabId(1),
            new ViewDefinition(ViewSourceKind.Board, "4", ViewLayout.Columns, "Board"),
            2,
            3,
            20) with
        {
            Board = board,
            Rows = rows,
        };
    }

    private static IssueSubtask Stub(string key, IssueStatus status)
    {
        return new IssueSubtask(key, "One", status, "Sub-task");
    }

    private static IssueSummary Row(string key, string type, string? parent, IssueStatus status)
    {
        var level = type == "Epic" ? 1 : type == "Sub-task" ? -1 : 0;

        return new IssueSummary(
            key,
            key,
            key,
            status,
            new IssueTypeSummary("10", type, level, level < 0),
            null,
            null,
            [],
            parent is null ? null : new IssueParent(parent, parent),
            null,
            "A");
    }
}
