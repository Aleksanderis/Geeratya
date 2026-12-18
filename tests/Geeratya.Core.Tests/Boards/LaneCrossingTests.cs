using Geeratya.Core.Boards;
using Geeratya.Core.Keymap;
using Geeratya.Core.Profiles;
using Geeratya.Core.State;
using Geeratya.Core.Views;
using Geeratya.Jira.Boards.Models;
using Geeratya.Jira.Search.Models;

namespace Geeratya.Core.Tests.Boards;

[Trait("Os", "Independent")]
public class LaneCrossingTests
{
    private static readonly AppReducer _reducer = new(DefaultKeymap.Load());

    private static readonly BoardConfiguration _configuration = new(
        4,
        "Board",
        BoardType.Kanban,
        [new BoardColumn("To Do", ["1"]), new BoardColumn("Done", ["4"])],
        "10001",
        null,
        null,
        null);

    [Fact]
    public void GivenTheLastCardOfAColumn_WhenPressingDownAndUp_ThenTheCursorCrossesToTheSameColumnOfTheNeighbourLane()
    {
        var down = Press(Stacked(), ActionIds.NavigateDown, 2);

        Assert.Equal("u2", down.Lane);
        Assert.Equal("B-1", down.SelectedKey);
        Assert.Equal(0, down.Cursor!.Column);

        var up = Press(down, ActionIds.NavigateUp, 1);

        Assert.Equal("u1", up.Lane);
        Assert.Equal("A-2", up.SelectedKey);
    }

    [Fact]
    public void GivenTheEndsOfTheBoard_WhenPressingPastThem_ThenTheCursorStaysAndDoesNotWrap()
    {
        Assert.Equal("A-1", Press(Stacked(), ActionIds.NavigateUp, 1).SelectedKey);
        Assert.Equal("C-1", Press(Stacked(), ActionIds.NavigateDown, 20).SelectedKey);
    }

    [Fact]
    public void GivenAFoldedLane_WhenCrossing_ThenItIsSkipped()
    {
        var folded = Press(Stacked() with { FoldedLanes = ["u2"] }, ActionIds.NavigateDown, 2);

        Assert.Equal("C-1", folded.SelectedKey);
        Assert.Equal(["u2"], folded.FoldedLanes);
    }

    [Fact]
    public void GivenTheNextLaneHasNoCardInTheColumn_WhenPressingDownAndUp_ThenItEntersThatLaneInItsNearestColumn()
    {
        var rows = Stacked().Rows.Where(row => row.Key is not ("B-3" or "C-1")).ToArray();
        var tab = ColumnsNavigation.Resync(Stacked() with { Rows = rows });
        var done = Press(tab, ActionIds.NavigateRight, 1);

        var second = Press(done, ActionIds.NavigateDown, 1);

        Assert.Equal("u2", second.Lane);
        Assert.Equal("B-1", second.SelectedKey);
        Assert.Equal(0, second.Cursor!.Column);

        // Both cards of the second lane, then the third lane has nothing in the first column.
        var third = Press(second, ActionIds.NavigateDown, 2);

        Assert.Equal("C-2", third.SelectedKey);
        Assert.Equal(1, third.Cursor!.Column);

        var back = Press(third, ActionIds.NavigateUp, 1);

        Assert.Equal("u2", back.Lane);
        Assert.Equal("B-2", back.SelectedKey);
        Assert.Equal(0, back.Cursor!.Column);
    }

    [Fact]
    public void GivenTwoColumnsEquallyNear_WhenCrossing_ThenTheLeftOneIsEntered()
    {
        var configuration = _configuration with
        {
            Columns = [new BoardColumn("To Do", ["1"]), new BoardColumn("Doing", ["2"]), new BoardColumn("Done", ["4"])],
        };
        IReadOnlyList<IssueSummary> rows =
        [
            Issue("A-1", "2", "u1", "Al"),
            Issue("B-1", "1", "u2", "Bo"),
            Issue("B-2", "4", "u2", "Bo"),
        ];
        var tab = ColumnsNavigation.Resync(
            Stacked() with { Board = configuration, Rows = rows, SelectedKey = "A-1" });

        Assert.Equal(1, tab.Cursor!.Column);
        Assert.Equal("B-1", Press(tab, ActionIds.NavigateDown, 1).SelectedKey);
    }

    [Fact]
    public void GivenALaneBelowTheScreen_WhenCrossingIntoIt_ThenItBecomesCurrentAndShows()
    {
        var tab = Stacked(visibleRows: 9);
        var layout = LaneRegions.Layout(tab);

        Assert.False(layout.Shows(layout.Regions[2]));

        var moved = Press(tab, ActionIds.NavigateDown, 4);
        var after = LaneRegions.Layout(moved);

        Assert.Equal("C-1", moved.SelectedKey);
        Assert.True(after.Shows(after.Regions[2]));
    }

    [Fact]
    public void GivenMarksOrNoStacking_WhenPressingDownAtTheEdge_ThenTheCursorStaysInItsLane()
    {
        var marked = Press(Stacked() with { Marks = ["A-1"] }, ActionIds.NavigateDown, 3);
        var single = Press(Stacked() with { StackLanes = false }, ActionIds.NavigateDown, 3);

        Assert.Equal("A-2", marked.SelectedKey);
        Assert.Equal(["A-1"], marked.Marks);
        Assert.Equal("A-2", single.SelectedKey);
    }

    [Fact]
    public void GivenTheUnmappedColumnInOneLaneOnly_WhenPressingDownAndUp_ThenTheNeighboursAreEnteredInTheirLastColumn()
    {
        IReadOnlyList<IssueSummary> rows = [.. Stacked().Rows, Issue("B-9", "99", "u2", "Bo")];
        var tab = ColumnsNavigation.Resync(Stacked() with { Rows = rows });
        var unmapped = ColumnsNavigation.Select(tab, "B-9", "u2");

        Assert.Equal(2, unmapped.Cursor!.Column);
        Assert.Equal("C-2", Press(unmapped, ActionIds.NavigateDown, 1).SelectedKey);
        Assert.Equal("A-3", Press(unmapped, ActionIds.NavigateUp, 1).SelectedKey);
    }

    [Fact]
    public void GivenACardPickedUpForRank_WhenPressingDownAtTheEdge_ThenTheCursorStaysInItsLane()
    {
        var tab = Press(Stacked() with { RankPickup = "A-1" }, ActionIds.NavigateDown, 3);

        Assert.Equal("u1", tab.Lane);
    }

    [Fact]
    public void GivenACursorInAMiddleLane_WhenJumpingTopAndBottom_ThenTheEndsOfTheWholeBoardAreSelectedAndShown()
    {
        var middle = Press(Stacked(visibleRows: 9), ActionIds.NavigateDown, 3);

        var bottom = Press(middle, ActionIds.NavigateBottom, 1);

        Assert.Equal("u3", bottom.Lane);
        Assert.Equal("C-1", bottom.SelectedKey);
        Assert.True(LaneRegions.Layout(bottom).Shows(LaneRegions.FocusRegion(bottom)));

        var top = Press(bottom, ActionIds.NavigateTop, 1);
        var layout = LaneRegions.Layout(top);

        Assert.Equal("u1", top.Lane);
        Assert.Equal("A-1", top.SelectedKey);
        Assert.Equal(0, layout.Scroll);
        Assert.True(layout.Shows(layout.Regions[0].Top));
    }

    [Fact]
    public void GivenTheLastColumnHasSeveralCards_WhenJumping_ThenTheFirstAndLastOfTheOpenLanesAreTaken()
    {
        IReadOnlyList<IssueSummary> rows = [.. Stacked().Rows, Issue("C-3", "4", "u3", "Cy")];
        var tab = ColumnsNavigation.Resync(Stacked() with { Rows = rows, FoldedLanes = ["u1"], Lane = "u2" });
        var done = Press(tab, ActionIds.NavigateRight, 1);

        var bottom = Press(done, ActionIds.NavigateBottom, 1);

        Assert.Equal("C-3", bottom.SelectedKey);
        Assert.Equal(1, bottom.Cursor!.Column);

        var top = Press(bottom, ActionIds.NavigateTop, 1);

        Assert.Equal("u2", top.Lane);
        Assert.Equal("B-3", top.SelectedKey);
        Assert.Equal(["u1"], top.FoldedLanes);
    }

    [Fact]
    public void GivenTheLastLaneHasNoCardInTheColumn_WhenJumpingBottom_ThenItsNearestColumnIsEntered()
    {
        var rows = Stacked().Rows.Where(row => row.Key != "C-1").ToArray();
        var tab = ColumnsNavigation.Resync(Stacked() with { Rows = rows });

        var bottom = Press(tab, ActionIds.NavigateBottom, 1);

        Assert.Equal("C-2", bottom.SelectedKey);
        Assert.Equal(1, bottom.Cursor!.Column);
    }

    [Fact]
    public void GivenAShortColumnInATallLastLane_WhenJumping_ThenEachEndIsScrolledFromItsSideOfTheBoard()
    {
        IReadOnlyList<IssueSummary> rows =
        [
            .. Stacked().Rows,
            .. Enumerable.Range(3, 20).Select(number => Issue($"C-{number}", "4", "u3", "Cy")),
        ];
        var tab = ColumnsNavigation.Resync(
            Stacked(visibleRows: 9) with { Rows = rows, FoldedLanes = ["u1"], Lane = "u2" });

        var bottom = Press(tab, ActionIds.NavigateBottom, 1);
        var end = LaneRegions.Layout(bottom);
        var last = end.Regions[2];

        // As far down as the card allows: its lane header at the top, not just the card at the bottom edge.
        Assert.Equal("C-1", bottom.SelectedKey);
        Assert.Equal(end.Strip, last.Top);
        Assert.Contains(
            Enumerable.Range(end.Strip, end.Body - end.Strip),
            row => ColumnsNavigation.IsCardAt(bottom, 100, 5, row));

        var top = Press(bottom, ActionIds.NavigateTop, 1);

        // The folded lane above the first open one shows too.
        Assert.Equal("B-1", top.SelectedKey);
        Assert.Equal(0, LaneRegions.Layout(top).Scroll);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void GivenMarksOrARankPickup_WhenJumpingBottom_ThenTheCursorStaysInItsLane(bool marked)
    {
        var tab = Stacked();
        tab = marked ? tab with { Marks = ["A-1"] } : tab with { RankPickup = "A-1" };

        var bottom = Press(tab, ActionIds.NavigateBottom, 1);

        Assert.Equal("u1", bottom.Lane);
        Assert.Equal("A-2", bottom.SelectedKey);
    }

    [Fact]
    public void GivenNoStacking_WhenJumping_ThenTheCursorStaysInTheColumnOfTheLane()
    {
        var bottom = Press(Stacked() with { StackLanes = false }, ActionIds.NavigateBottom, 1);

        Assert.Equal("u1", bottom.Lane);
        Assert.Equal("A-2", bottom.SelectedKey);
        Assert.Equal("A-1", Press(bottom, ActionIds.NavigateTop, 1).SelectedKey);
    }

    private static TabState Press(TabState tab, string action, int times)
    {
        var profile = new Profile("work", "https://work.atlassian.net", "me@work.test");
        var session = SiteSession.Empty(profile) with { Tabs = [tab], Active = tab.Id };
        var state = AppState.Initial with { Profiles = ProfileCatalog.Empty.With(profile), Session = session };

        for (var press = 0; press < times; press++)
        {
            state = _reducer.Reduce(state, new ActionRequested(action)).State;
        }

        return state.Session.Tabs.Single();
    }

    private static TabState Stacked(int visibleRows = 37)
    {
        var definition = new ViewDefinition(ViewSourceKind.Board, "4", ViewLayout.Columns, "Board");
        var opened = TabState.Opened(new TabId(1), definition, 1, 1, visibleRows);
        IReadOnlyList<IssueSummary> rows =
        [
            Issue("A-1", "1", "u1", "Al"),
            Issue("A-2", "1", "u1", "Al"),
            Issue("A-3", "4", "u1", "Al"),
            Issue("B-1", "1", "u2", "Bo"),
            Issue("B-2", "1", "u2", "Bo"),
            Issue("B-3", "4", "u2", "Bo"),
            Issue("C-1", "1", "u3", "Cy"),
            Issue("C-2", "4", "u3", "Cy"),
        ];

        return ColumnsNavigation.Resync(opened with
        {
            Load = LoadState.Idle,
            Rows = rows,
            Board = _configuration,
            SelectedKey = rows[0].Key,
            KeyWidth = 3,
            ViewWidth = 100,
            Swimlane = SwimlaneKind.Assignee,
            Lane = "u1",
            StackLanes = true,
        });
    }

    private static IssueSummary Issue(string key, string statusId, string account, string name)
    {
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
