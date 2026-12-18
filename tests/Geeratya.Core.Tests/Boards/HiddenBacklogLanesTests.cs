using Geeratya.Core.Boards;
using Geeratya.Core.Views;
using Geeratya.Jira.Boards.Models;
using Geeratya.Jira.Search.Models;

namespace Geeratya.Core.Tests.Boards;

[Trait("Os", "Independent")]
public class HiddenBacklogLanesTests
{
    private static readonly BoardConfiguration _configuration = new(
        4,
        "Board",
        BoardType.Kanban,
        [new BoardColumn("Backlog", ["0"]), new BoardColumn("To Do", ["1"]), new BoardColumn("Done", ["4"])],
        "10001",
        null,
        null,
        null);

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void GivenIssuesInTheHiddenBacklogColumn_WhenGrouping_ThenTheyMakeNoLaneAndAreNotCounted(bool stacked)
    {
        var tab = Tab(_configuration, stacked);

        var lanes = ColumnsNavigation.LanesOf(tab);

        Assert.Equal([("u2", 1), ("u3", 1)], lanes.Select(lane => (lane.Key, lane.Count)));
        Assert.Equal("Lane 1/2: Bo", BoardViewOptions.LaneLabel(tab));
        Assert.Equal("B-2", tab.SelectedKey);
        Assert.Equal(["B-2"], ColumnsNavigation.ColumnsOf(tab).SelectMany(column => column.Rows).Select(row => row.Key));
    }

    [Fact]
    public void GivenAParentWhoseOnlySubtaskIsInTheBacklog_WhenStackingByParent_ThenItsCardIsInTheLeftoverLane()
    {
        var parent = new IssueParent("B-2", "Summary");
        var tab = ColumnsNavigation.Resync(Tab(_configuration, true) with
        {
            Rows = [Issue("B-2", "1", "u2"), Issue("B-3", "0", "u2") with { Parent = parent }],
            Swimlane = SwimlaneKind.Parent,
        });

        Assert.Equal([(Swimlanes.LeftoverKey, 1)], ColumnsNavigation.LanesOf(tab).Select(lane => (lane.Key, lane.Count)));
        Assert.Equal(["B-2"], ColumnsNavigation.ColumnsOf(tab).SelectMany(column => column.Rows).Select(row => row.Key));
    }

    [Fact]
    public void GivenEveryCardInTheBacklog_WhenGrouping_ThenNoStripRowIsKept()
    {
        var tab = Tab(_configuration, false) with { Rows = [Issue("A-1", "0", "u1")] };

        Assert.False(LaneStrip.IsShown(tab));
    }

    [Fact]
    public void GivenATeamManagedBoard_WhenGrouping_ThenTheBacklogColumnCounts()
    {
        var tab = Tab(_configuration with { Type = BoardType.Simple }, false);

        Assert.Equal(
            [("u1", 1), ("u2", 2), ("u3", 1)],
            ColumnsNavigation.LanesOf(tab).Select(lane => (lane.Key, lane.Count)));
    }

    [Fact]
    public void GivenLanesBuiltBeforeTheBoardArrived_WhenItArrives_ThenTheyAreRebuilt()
    {
        var early = Tab(null, false);

        Assert.Equal(3, ColumnsNavigation.LanesOf(early).Count);
        Assert.Equal(2, ColumnsNavigation.LanesOf(early with { Board = _configuration }).Count);
    }

    private static TabState Tab(BoardConfiguration? configuration, bool stacked)
    {
        var definition = new ViewDefinition(ViewSourceKind.Board, "4", ViewLayout.Columns, "Board");
        var opened = TabState.Opened(new TabId(1), definition, 1, 1, 37);
        IReadOnlyList<IssueSummary> rows =
        [
            Issue("A-1", "0", "u1"),
            Issue("B-1", "0", "u2"),
            Issue("B-2", "1", "u2"),
            Issue("C-1", "4", "u3"),
        ];

        return ColumnsNavigation.Resync(opened with
        {
            Load = LoadState.Idle,
            Rows = rows,
            Board = configuration,
            ViewWidth = 100,
            Swimlane = SwimlaneKind.Assignee,
            StackLanes = stacked,
        });
    }

    private static IssueSummary Issue(string key, string statusId, string account)
    {
        var name = account switch { "u1" => "Al", "u2" => "Bo", _ => "Cy" };

        return new IssueSummary(
            key,
            key,
            "Summary",
            new IssueStatus(statusId, "Status", "new"),
            new IssueTypeSummary("10", "Task", 0, false),
            null,
            new IssueAssignee(account, name),
            [],
            null,
            null,
            "A");
    }
}
