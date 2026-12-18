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
