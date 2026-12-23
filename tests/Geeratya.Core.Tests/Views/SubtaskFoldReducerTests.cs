using Geeratya.Core.Keymap;
using Geeratya.Core.Profiles;
using Geeratya.Core.Selection;
using Geeratya.Core.State;
using Geeratya.Core.Views;
using Geeratya.Jira.Boards.Models;
using Geeratya.Jira.Paging;
using Geeratya.Jira.Search.Models;

namespace Geeratya.Core.Tests.Views;

/// <summary>Folded sub-task cards through the reducer: what a load, a toggle or a layout switch leaves selected.</summary>
[Trait("Os", "Independent")]
public class SubtaskFoldReducerTests
{
    private static readonly DateTimeOffset _now = new(2026, 11, 2, 12, 0, 0, TimeSpan.Zero);
    private static readonly Profile _work = new("work", "https://work.atlassian.net", "me@work.test");
    private static readonly IssueStatus _toDo = new("1", "To Do", "new");

    private static readonly BoardConfiguration _configuration = new(
        4,
        "GCM board",
        BoardType.Kanban,
        [new BoardColumn("To Do", ["1"]), new BoardColumn("Done", ["2"])],
        "10001",
        null,
        null,
        null);

    private readonly AppReducer _reducer = new(DefaultKeymap.Load());

    [Fact]
    public void GivenASubtaskRankedFirst_WhenTheBoardLoads_ThenTheSelectionIsOnTheVisibleCard()
    {
        var state = Load(Open(), Page(Subtask("A-2", "A-1"), Parent("A-1", "A-2")));

        var tab = state.Session.Tabs[0];

        Assert.Equal("A-1", tab.SelectedKey);
        Assert.Equal(["A-1"], RowSelection.Targets(tab));
        Assert.Empty(tab.ExpandedSubtasks);
    }

    [Fact]
    public void GivenTheSelectedCardGone_WhenARefreshLeavesAFoldedSubtaskInItsPlace_ThenTheSelectionIsVisible()
    {
        var state = Load(Open(), Page(Card("A-0"), Subtask("A-2", "A-1"), Parent("A-1", "A-2")));
        var refreshing = Refreshing(state);

        var next = Load(refreshing, Page(Subtask("A-2", "A-1"), Parent("A-1", "A-2")));

        var tab = next.Session.Tabs[0];
        Assert.Equal("A-1", tab.SelectedKey);
        Assert.Equal(["A-1"], RowSelection.Targets(tab));
    }

    [Fact]
    public void GivenASelectedListedSubtask_WhenARefreshArrives_ThenItStaysSelected()
    {
        var state = Load(Open(), Page(Parent("A-1", "A-2"), Card("A-3")));
        var onSubtask = Press(state, "z", "a", "j");

        var next = Load(Refreshing(onSubtask), Page(Parent("A-1", "A-2"), Card("A-3"), Card("A-4")));

        var tab = next.Session.Tabs[0];
        Assert.Equal("A-2", tab.SelectedKey);
        Assert.Equal(["A-2"], RowSelection.Targets(tab));
    }

    [Fact]
    public void GivenASelectedListedSubtask_WhenItsParentLeavesTheColumn_ThenTheTargetIsTheCursorCard()
    {
        var state = Load(Open(), Page(Parent("A-1", "A-2"), Card("A-3"), Card("A-4")));
        var onSubtask = Press(state, "z", "a", "j");
        var parent = Parent("A-1", "A-2") with { Status = new IssueStatus("2", "Done", "done") };

        var next = Load(Refreshing(onSubtask), Page(Card("A-3"), Card("A-4"), parent));

        var tab = next.Session.Tabs[0];
        var highlighted = ColumnsNavigation.SelectedIssue(tab)!.Key;
        Assert.Equal(highlighted, tab.SelectedKey);
        Assert.Equal([highlighted], RowSelection.Targets(tab));
    }

    [Fact]
    public void GivenASelectedSubtaskCard_WhenARefreshNoLongerReturnsIt_ThenNothingUnfoldsForIt()
    {
        var moved = Subtask("A-2", "A-1") with { Status = new IssueStatus("2", "Done", "done") };
        var state = Press(Load(Open(), Page(Parent("A-1", "A-2"), moved)), "l");

        var next = Load(Refreshing(state), Page(Parent("A-1", "A-2")));

        var tab = next.Session.Tabs[0];
        Assert.Equal(["A-2"], RowSelection.Targets(state.Session.Tabs[0]));
        Assert.Empty(tab.ExpandedSubtasks);
        Assert.Equal("A-1", tab.SelectedKey);
    }

    [Fact]
    public void GivenASubtaskSelectedInTheList_WhenSwitchingAndFolding_ThenTheCursorIsOnTheParent()
    {
        var state = InList(Load(Open(), Page(Parent("A-1", "A-2"), Card("A-3"), Subtask("A-2", "A-1"))), "A-2", []);
        var columns = ToColumns(state);

        var closed = Press(columns, "z", "a");

        var tab = closed.Session.Tabs[0];
        Assert.Equal("A-1", ColumnsNavigation.SelectedIssue(tab)?.Key);
        Assert.Equal(["A-1"], RowSelection.Targets(tab));
        Assert.Empty(tab.ExpandedSubtasks);
    }

    [Fact]
    public void GivenASubtaskMarkedInTheList_WhenSwitchingToColumns_ThenItIsOnScreen()
    {
        var state = InList(Load(Open(), Page(Parent("A-1", "A-2"), Subtask("A-2", "A-1"))), "A-1", ["A-2"]);

        var columns = ToColumns(state);

        Assert.Equal(["A-1"], columns.Session.Tabs[0].ExpandedSubtasks);
    }

    [Fact]
    public void GivenAQuickFilter_WhenALaterPageBringsASubtask_ThenItsParentUnfoldsAndAFoldedOneStaysFolded()
    {
        var opened = Open();
        var filtered = With(opened, opened.Session.Tabs[0] with { ActiveQuickFilters = [1] });
        var first = Load(
            filtered,
            Page(PageCursor.Offset(100), Parent("A-1", "A-2"), Subtask("A-2", "A-1"), Parent("B-1", "B-2")));
        var folded = With(first, first.Session.Tabs[0] with { ExpandedSubtasks = [] });

        var next = Load(Paging(folded), Page(Subtask("B-2", "B-1")));

        Assert.Equal(["A-1"], first.Session.Tabs[0].ExpandedSubtasks);
        Assert.Equal(["B-1"], next.Session.Tabs[0].ExpandedSubtasks);
    }

    private static AppState With(AppState state, TabState tab)
    {
        return state with { Session = state.Session with { Tabs = [tab] } };
    }

    private static AppState Refreshing(AppState state)
    {
        var tab = state.Session.Tabs[0];

        return With(state, tab with { Load = new Loading(LoadReason.Refresh), RequestId = 99 });
    }

    private static AppState Paging(AppState state)
    {
        var tab = state.Session.Tabs[0];

        return With(state, tab with { Load = new Loading(LoadReason.NextPage), RequestId = 98 });
    }

    private static AppState InList(AppState state, string selected, string[] marks)
    {
        var tab = state.Session.Tabs[0];
        var index = tab.Rows.ToList().FindIndex(row => row.Key == selected);
        var definition = tab.Definition with { Layout = ViewLayout.List };

        return With(
            state,
            tab with { Definition = definition, Selected = index, SelectedKey = selected, Marks = marks, Cursor = null });
    }

    private AppState ToColumns(AppState state)
    {
        var tab = state.Session.Tabs[0];

        return _reducer.Reduce(state, new ViewLayoutChanged(tab.Id, ViewLayout.Columns)).State;
    }

    private AppState Open()
    {
        var start = AppState.Initial with
        {
            Profiles = ProfileCatalog.Empty.With(_work),
            Session = SiteSession.Empty(_work),
        };
        var definition = new ViewDefinition(ViewSourceKind.Board, "4", ViewLayout.Columns, "GCM board");
        var opened = _reducer.Reduce(start, new ViewOpenRequested(definition)).State;
        var tab = opened.Session.Tabs[0];

        return _reducer.Reduce(opened, new BoardConfigurationLoaded(tab.Id, tab.RequestId, _configuration)).State;
    }

    private AppState Load(AppState state, IssuePage page)
    {
        var tab = state.Session.Tabs[0];

        return _reducer.Reduce(state, new ViewPageLoaded(tab.Id, tab.RequestId, page, _now)).State;
    }

    private AppState Press(AppState state, params string[] keys)
    {
        return keys.Aggregate(state, (current, key) => _reducer.Reduce(current, new KeyPressed(key)).State);
    }

    private static IssuePage Page(params IssueSummary[] rows)
    {
        return Page(null, rows);
    }

    private static IssuePage Page(PageCursor? next, params IssueSummary[] rows)
    {
        return new IssuePage(rows, next, null);
    }

    private static IssueSummary Card(string key)
    {
        return new IssueSummary(
            key,
            key,
            key,
            _toDo,
            new IssueTypeSummary("10", "Story", 0, false),
            null,
            null,
            [],
            null,
            null,
            "A");
    }

    private static IssueSummary Parent(string key, string subtask)
    {
        return Card(key) with { Subtasks = [new IssueSubtask(subtask, "One", _toDo, "Sub-task")] };
    }

    private static IssueSummary Subtask(string key, string parent)
    {
        return Card(key) with
        {
            IssueType = new IssueTypeSummary("11", "Sub-task", -1, true),
            Parent = new IssueParent(parent, parent),
        };
    }
}
